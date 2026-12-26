namespace ChristmasBox.Services;

internal readonly record struct ReactionRecordingRunResult(
    ReactionRecordingOutcome Outcome, bool ResourcesReleased);

internal sealed class ReactionRecordingSessions
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, ReactionRecordingOutcome> _completed = new();
    private readonly Func<Guid, string, ReactionRecordingOptions, Action, CancellationToken, Task<ReactionRecordingRunResult>> _run;
    private Session? _active;

    public event EventHandler<ReactionRecordingOutcome>? RecordingFailed;

    public ReactionRecordingSessions(
        Func<Guid, string, ReactionRecordingOptions, Action, CancellationToken, Task<ReactionRecordingRunResult>> run)
    {
        _run = run;
    }

    public async Task<ReactionRecordingOutcome> StartAsync(
        Guid sessionId, string path, CancellationToken cancellationToken = default,
        ReactionRecordingOptions? options = null)
    {
        if (sessionId == Guid.Empty || string.IsNullOrWhiteSpace(path))
        {
            return new(sessionId, ReactionRecordingStatus.Failed, Error: "Een sessie-ID en opnamepad zijn vereist.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return new(sessionId, ReactionRecordingStatus.Cancelled);
        }

        Session session;
        await _gate.WaitAsync();
        try
        {
            if (_active is not null)
            {
                return new(sessionId, ReactionRecordingStatus.Busy, Error: "De camera is al in gebruik.");
            }
            if (_completed.ContainsKey(sessionId))
            {
                return new(sessionId, ReactionRecordingStatus.SessionMismatch, Error: "Deze sessie-ID is al gebruikt.");
            }

            session = new Session(sessionId, path, options ?? new());
            _active = session;
        }
        finally
        {
            _gate.Release();
        }

        _ = RunSessionAsync(session).ContinueWith(
            task => System.Diagnostics.Debug.WriteLine(task.Exception),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        using var registration = cancellationToken.Register(session.RequestStop);
        try
        {
            return await session.Started.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            session.RequestStop();
            return new(sessionId, ReactionRecordingStatus.Cancelled);
        }
    }

    public async Task<ReactionRecordingOutcome> StopAsync(
        Guid sessionId, CancellationToken cancellationToken = default)
    {
        Session session;
        await _gate.WaitAsync();
        try
        {
            if (_completed.TryGetValue(sessionId, out var completed))
            {
                return completed;
            }
            if (_active is null || _active.Id != sessionId)
            {
                return new(sessionId, ReactionRecordingStatus.SessionMismatch, Error: "Onbekende opnamesessie.");
            }
            session = _active;
        }
        finally
        {
            _gate.Release();
        }

        session.RequestStop();
        try
        {
            return await session.Finished.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(sessionId, ReactionRecordingStatus.Cancelled);
        }
    }

    private async Task RunSessionAsync(Session session)
    {
        ReactionRecordingRunResult result;
        try
        {
            result = await _run(session.Id, session.Path, session.Options, () =>
            {
                if (!session.Stop.IsCancellationRequested)
                {
                    session.Started.TrySetResult(new(session.Id, ReactionRecordingStatus.Started, session.Path));
                }
            }, session.Stop.Token);
        }
        catch (Exception ex)
        {
            result = new(new(session.Id, ReactionRecordingStatus.Failed, Error: ex.Message), false);
        }

        await _gate.WaitAsync();
        try
        {
            if (result.ResourcesReleased && ReferenceEquals(_active, session))
            {
                _active = null;
            }
            _completed.Add(session.Id, result.Outcome);
            var startOutcome = result.Outcome.Status == ReactionRecordingStatus.Completed
                ? new ReactionRecordingOutcome(session.Id, ReactionRecordingStatus.Failed,
                    Error: "De opname is gestopt voordat deze begon.")
                : result.Outcome;
            session.Started.TrySetResult(startOutcome);
            session.Finished.TrySetResult(result.Outcome);
        }
        finally
        {
            _gate.Release();
        }

        if (result.Outcome.Status == ReactionRecordingStatus.Failed
            && session.Started.Task.Result.Status == ReactionRecordingStatus.Started)
        {
            try
            {
                RecordingFailed?.Invoke(this, result.Outcome);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Recording failure notification failed: {ex}");
            }
        }
    }

    private sealed class Session(Guid id, string path, ReactionRecordingOptions options)
    {
        public Guid Id { get; } = id;
        public string Path { get; } = path;
        public ReactionRecordingOptions Options { get; } = options;
        public CancellationTokenSource Stop { get; } = new();
        public TaskCompletionSource<ReactionRecordingOutcome> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<ReactionRecordingOutcome> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void RequestStop() => Stop.Cancel();
    }
}
