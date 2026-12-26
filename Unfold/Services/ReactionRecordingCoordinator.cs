using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Services;

public enum ReactionIndicatorState
{
    Hidden,
    Pending,
    Recording,
    Stopping,
    Unavailable
}

public sealed class ReactionRecordingCoordinator : ObservableObject
{
    private readonly IReactionRecordingTestService _recording;
    private readonly ILogger<ReactionRecordingCoordinator> _logger;
    private readonly Action<Action> _dispatch;
    private readonly Func<Task<bool>> _permissionGranted;
    private readonly Func<Task<bool>>? _microphonePermissionGranted;
    private readonly Func<Guid, string> _outputPath;
    private readonly Func<Guid, string, Task<string>>? _publishRecording;
    private readonly Action? _reportGalleryFailure;
    private readonly TimeSpan _startupTimeout;
    private Opening? _opening;
    private Func<Task<bool>>? _indicatorVisible;
    private bool _preflightApproved;
    private ReactionRecordingOptions _options = new();
    private ReactionIndicatorState _indicator;
    private long _generation;
    private bool _skippedCurrentOpening;

    public ReactionRecordingCoordinator(
        IReactionRecordingTestService recording,
        ILogger<ReactionRecordingCoordinator> logger,
        Action<Action> dispatch,
        Func<Task<bool>> permissionGranted,
        Func<Guid, string> outputPath,
        TimeSpan? startupTimeout = null,
        Func<Guid, string, Task<string>>? publishRecording = null,
        Action? reportGalleryFailure = null,
        Func<Task<bool>>? microphonePermissionGranted = null)
    {
        _recording = recording;
        _logger = logger;
        _dispatch = dispatch;
        _permissionGranted = permissionGranted;
        _microphonePermissionGranted = microphonePermissionGranted;
        _outputPath = outputPath;
        _startupTimeout = startupTimeout ?? TimeSpan.FromSeconds(15);
        _publishRecording = publishRecording;
        _reportGalleryFailure = reportGalleryFailure;
        _recording.RecordingFailed += OnRecordingFailed;
    }

    public ReactionIndicatorState Indicator => _indicator;
    internal bool HasOutstandingSession => _opening is not null;
    public bool IsIndicatorVisible => _indicator != ReactionIndicatorState.Hidden;
    public bool CanStopRecording => _indicator is ReactionIndicatorState.Pending or ReactionIndicatorState.Recording;
    public string IndicatorText => _indicator switch
    {
        ReactionIndicatorState.Recording => "● REC",
        ReactionIndicatorState.Stopping => "OPNAME STOPT…",
        ReactionIndicatorState.Unavailable => "OPNAME NIET BESCHIKBAAR",
        _ => "CAMERA…"
    };

    public void ApprovePreflight(bool consentDeclared, Func<Task<bool>> indicatorVisible, ReactionRecordingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(indicatorVisible);
        if (!consentDeclared)
        {
            EndPreparation();
            throw new ArgumentException("De voorbereider moet de toestemming van de ontvanger bevestigen.", nameof(consentDeclared));
        }
        options ??= new();
        if (options.ValidationError is { } error)
        {
            EndPreparation();
            throw new ArgumentException(error, nameof(options));
        }
        _preflightApproved = true;
        _indicatorVisible = indicatorVisible;
        _options = options;
        _logger.LogInformation("Preparer declared recipient consent and camera preflight was approved.");
    }

    public async Task<bool> VerifyReadyPreflightAsync()
    {
        if (!_preflightApproved)
        {
            return false;
        }

        var generation = _generation;
        var options = _options;
        return await _permissionGranted()
            && (options.Mode != ReactionRecordingMode.VideoWithAudio
                || (_microphonePermissionGranted is not null && await _microphonePermissionGranted()))
            && _preflightApproved && generation == _generation;
    }

    public void EndPreparation()
    {
        _generation++;
        _skippedCurrentOpening = false;
        _preflightApproved = false;
        _options = new();
        _indicatorVisible = null;
        StopOpening("preparation cancelled");
        if (_opening is null)
        {
            SetIndicator(ReactionIndicatorState.Hidden);
        }
    }

    public void StopByUser() => EndPreparation();

    public void AcceptedOpen()
    {
        var generation = ++_generation;
        _skippedCurrentOpening = false;
        _logger.LogInformation("Accepted OPEN received.");
        if (!_preflightApproved || _indicatorVisible is null)
        {
            _logger.LogInformation("Reaction capture skipped: disabled or preflight not approved.");
            return;
        }
        if (_opening is not null)
        {
            _logger.LogInformation("Reaction capture skipped: another session is still active or finalizing.");
            _skippedCurrentOpening = true;
            SetIndicator(ReactionIndicatorState.Stopping);
            return;
        }

        var id = Guid.NewGuid();
        var options = _options;
        if (options.Preview is { } preview)
        {
            try
            {
                preview.Arm(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reaction preview could not be prepared for session {SessionId}.", id);
                try
                {
                    preview.RecordingStopped(id);
                }
                catch (Exception cleanupError)
                {
                    _logger.LogError(cleanupError, "Reaction preview cleanup failed for session {SessionId}.", id);
                }
                options = options with { Preview = null, PreviewConsent = false };
            }
        }
        var opening = new Opening(id, generation, _indicatorVisible, options);
        _opening = opening;
        SetIndicator(ReactionIndicatorState.Pending);
        _logger.LogInformation("Reaction recording requested for session {SessionId}.", opening.Id);
        _ = Task.Run(() => RunOpeningAsync(opening)).ContinueWith(
            task => _logger.LogError(task.Exception, "Unexpected reaction recording coordinator failure."),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    public void AcceptedClose()
    {
        _generation++;
        _skippedCurrentOpening = false;
        _logger.LogInformation("CLOSE received.");
        StopOpening("box closed");
        if (_opening is null)
        {
            SetIndicator(ReactionIndicatorState.Hidden);
        }
    }

    private void StopOpening(string reason)
    {
        if (_opening is not { } opening || opening.Ended)
        {
            return;
        }
        opening.Ended = true;
        StopPreview(opening);
        SetIndicator(ReactionIndicatorState.Stopping);
        opening.End.TrySetResult();
        opening.Cancellation.Cancel();
        _logger.LogInformation("Stop requested for reaction session {SessionId}: {Reason}.", opening.Id, reason);
    }

    private async Task RunOpeningAsync(Opening opening)
    {
        var requested = false;
        var busy = false;
        var started = false;
        try
        {
            opening.Cancellation.CancelAfter(_startupTimeout);
            await Task.Delay(TimeSpan.FromMilliseconds(100), opening.Cancellation.Token);
            if (!await AwaitCheckAsync(_permissionGranted(), opening.Cancellation.Token))
            {
                _logger.LogWarning("Reaction recording skipped for {SessionId}: CAMERA permission is not granted.", opening.Id);
                MarkUnavailable(opening);
                return;
            }
            if (opening.Options.Mode == ReactionRecordingMode.VideoWithAudio
                && (_microphonePermissionGranted is null
                    || !await AwaitCheckAsync(_microphonePermissionGranted(), opening.Cancellation.Token)))
            {
                _logger.LogWarning("Reaction recording skipped for {SessionId}: microphone permission is not granted.", opening.Id);
                MarkUnavailable(opening);
                return;
            }
            if (!await WaitForIndicatorAsync(opening))
            {
                _logger.LogWarning("Reaction recording skipped for {SessionId}: indicator is not visible.", opening.Id);
                MarkUnavailable(opening);
                return;
            }
            opening.Cancellation.Token.ThrowIfCancellationRequested();
            var path = _outputPath(opening.Id);
            opening.Cancellation.Token.ThrowIfCancellationRequested();
            requested = true;
            var outcome = await _recording.StartRecordingAsync(opening.Id, path, opening.Cancellation.Token, opening.Options);
            busy = outcome.Status == ReactionRecordingStatus.Busy;
            if (outcome.Status != ReactionRecordingStatus.Started)
            {
                _logger.LogWarning("Reaction recording skipped or failed for {SessionId}: {Status}, {Error}.",
                    opening.Id, outcome.Status, outcome.Error);
                if (busy)
                {
                    MarkUnavailable(opening);
                }
                else
                {
                    MarkStopping(opening);
                }
                return;
            }

            started = true;
            _logger.LogInformation("Reaction camera started for session {SessionId}.", opening.Id);
            opening.Cancellation.CancelAfter(Timeout.InfiniteTimeSpan);
            opening.Cancellation.Token.ThrowIfCancellationRequested();
            _dispatch(() =>
            {
                if (ReferenceEquals(_opening, opening) && opening.Generation == _generation
                    && !opening.Ended && !opening.Failed
                    && !opening.Cancellation.IsCancellationRequested)
                {
                    SetIndicator(ReactionIndicatorState.Recording);
                }
            });
            await opening.End.Task.WaitAsync(opening.Cancellation.Token);
        }
        catch (OperationCanceledException) when (opening.Cancellation.IsCancellationRequested)
        {
            if (!opening.Ended && !opening.Failed)
            {
                _logger.LogWarning("Reaction recording startup timed out for session {SessionId}.", opening.Id);
                if (requested)
                {
                    MarkStopping(opening);
                }
                else
                {
                    MarkUnavailable(opening);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reaction recording failed for session {SessionId}.", opening.Id);
            if (requested)
            {
                MarkStopping(opening);
            }
            else
            {
                MarkUnavailable(opening);
            }
        }
        finally
        {
            var cleanupCertain = true;
            if (requested && !busy)
            {
                try
                {
                    var outcome = await _recording.StopRecordingAsync(opening.Id);
                    if (outcome.Status == ReactionRecordingStatus.Completed)
                    {
                        _logger.LogInformation("Reaction camera stopped for session {SessionId}.", opening.Id);
                        _logger.LogInformation("Reaction MP4 finalized for session {SessionId}: {Path}.",
                            opening.Id, outcome.Path);
                        QueueGalleryPublication(opening.Id, outcome.Path);
                    }
                    else if (outcome.Status != ReactionRecordingStatus.SessionMismatch || started)
                    {
                        _logger.LogWarning("Reaction finalization failed for {SessionId}: {Status}, {Error}.",
                            opening.Id, outcome.Status, outcome.Error);
                    }
                    if (started && outcome.Status is not (ReactionRecordingStatus.Completed
                        or ReactionRecordingStatus.Failed or ReactionRecordingStatus.Cancelled))
                    {
                        cleanupCertain = false;
                    }
                }
                catch (Exception ex)
                {
                    cleanupCertain = false;
                    _logger.LogError(ex, "Reaction finalization failed for session {SessionId}.", opening.Id);
                }
            }
            _dispatch(() =>
            {
                StopPreview(opening);
                if (!cleanupCertain)
                {
                    if (ReferenceEquals(_opening, opening))
                    {
                        SetIndicator(ReactionIndicatorState.Stopping);
                    }
                    return;
                }
                if (ReferenceEquals(_opening, opening))
                {
                    _opening = null;
                    if (opening.Generation == _generation)
                    {
                        SetIndicator(opening.Failed && !opening.Ended
                            ? ReactionIndicatorState.Unavailable : ReactionIndicatorState.Hidden);
                    }
                    else if (_indicator == ReactionIndicatorState.Stopping)
                    {
                        SetIndicator(_skippedCurrentOpening
                            ? ReactionIndicatorState.Unavailable : ReactionIndicatorState.Hidden);
                    }
                }

                opening.Cancellation.Dispose();
            });
        }
    }

    private void QueueGalleryPublication(Guid sessionId, string? path)
    {
        if (_publishRecording is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    throw new InvalidDataException("Het pad van de afgeronde opname ontbreekt.");
                }
                var uri = await _publishRecording(sessionId, path);
                _logger.LogInformation("Reaction MP4 published to gallery for session {SessionId}: {Uri}.",
                    sessionId, uri);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reaction gallery publication failed for session {SessionId}; private recording retained at {Path}.",
                    sessionId, path);
                try
                {
                    _reportGalleryFailure?.Invoke();
                }
                catch (Exception notificationError)
                {
                    _logger.LogError(notificationError, "Reaction gallery failure notification failed.");
                }
            }
        });
    }

    private async Task<bool> WaitForIndicatorAsync(Opening opening)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (await AwaitCheckAsync(opening.IndicatorVisible(), opening.Cancellation.Token))
            {
                return true;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(100), opening.Cancellation.Token);
        }
        return false;
    }

    private async Task<bool> AwaitCheckAsync(Task<bool> check, CancellationToken cancellationToken)
    {
        try
        {
            return await check.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _ = check.ContinueWith(task => _logger.LogError(task.Exception, "Reaction preflight check failed."),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
    }

    private void OnRecordingFailed(object? sender, ReactionRecordingOutcome outcome)
    {
        _dispatch(() =>
        {
            if (_opening is not { } opening || opening.Id != outcome.SessionId)
            {
                return;
            }
            opening.Failed = true;
            StopPreview(opening);
            _logger.LogError("Reaction recording failed for {SessionId}: {Error}.", outcome.SessionId, outcome.Error);
            if (opening.Generation == _generation && !opening.Ended)
            {
                SetIndicator(ReactionIndicatorState.Unavailable);
            }
            opening.End.TrySetResult();
            opening.Cancellation.Cancel();
        });
    }

    private void MarkUnavailable(Opening opening) => _dispatch(() =>
    {
        if (ReferenceEquals(_opening, opening) && opening.Generation == _generation && !opening.Ended)
        {
            opening.Failed = true;
            StopPreview(opening);
            SetIndicator(ReactionIndicatorState.Unavailable);
        }
    });

    private void MarkStopping(Opening opening) => _dispatch(() =>
    {
        if (ReferenceEquals(_opening, opening) && opening.Generation == _generation && !opening.Ended)
        {
            opening.Failed = true;
            StopPreview(opening);
            SetIndicator(ReactionIndicatorState.Stopping);
        }
    });

    private void StopPreview(Opening opening)
    {
        try
        {
            opening.Options.Preview?.RecordingStopped(opening.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reaction preview cleanup failed for session {SessionId}.", opening.Id);
        }
    }

    private void SetIndicator(ReactionIndicatorState state)
    {
        if (SetProperty(ref _indicator, state, nameof(Indicator)))
        {
            OnPropertyChanged(nameof(IsIndicatorVisible));
            OnPropertyChanged(nameof(CanStopRecording));
            OnPropertyChanged(nameof(IndicatorText));
        }
    }

    private sealed class Opening(Guid id, long generation, Func<Task<bool>> indicatorVisible, ReactionRecordingOptions options)
    {
        public Guid Id { get; } = id;
        public long Generation { get; } = generation;
        public Func<Task<bool>> IndicatorVisible { get; } = indicatorVisible;
        public ReactionRecordingOptions Options { get; } = options;
        public CancellationTokenSource Cancellation { get; } = new();
        public TaskCompletionSource End { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Ended;
        public volatile bool Failed;
    }
}
