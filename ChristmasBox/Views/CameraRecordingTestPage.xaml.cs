using ChristmasBox.Services;
using ChristmasBox.Models;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;

namespace ChristmasBox.Views;

public partial class CameraRecordingTestPage : ContentPage
{
    private readonly IReactionRecordingTestService _recordingService;
    private readonly IVideoCatalogService _videoCatalog;
    private readonly MediaElement TestPlayer;
    private string? _activeRecordingPath;
    private Guid? _activeSessionId;
    private string? _storyVideoPath;
    private string? _localVideoPath;
    private bool _isRecording;
    private bool _isStarting;
    private bool _isSelectingVideo;
    private bool _isPreparingVideo;
    private bool _consentConfirmed;
    private bool _isWindowSubscribed;
    private bool _isReviewing;
    private bool _isRecordingPlayback;
    private bool _reviewPlaybackPending;
    private bool _combinedPlaybackPending;
    private bool _isFullscreenTest;
    private CancellationTokenSource? _startCancellation;
    private Task? _startTask;
    private Task? _stopTask;
    private Window? _subscribedWindow;
    private int _reviewRevision;
    private int _videoSelectionRevision;

    public CameraRecordingTestPage(
        IReactionRecordingTestService recordingService,
        IVideoCatalogService videoCatalog)
    {
        InitializeComponent();
        _recordingService = recordingService;
        _videoCatalog = videoCatalog;
        TestPlayer = new MediaElement
        {
            AndroidViewType = AndroidViewType.TextureView,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Aspect = Aspect.AspectFit,
            ShouldShowPlaybackControls = false,
            ShouldAutoPlay = false,
            ShouldLoopPlayback = false,
            ShouldMute = false,
            Volume = 1
        };
        TestPlayer.MediaOpened += OnTestPlayerMediaOpened;
        TestPlayer.MediaFailed += OnTestPlayerMediaFailed;
        TestPlayerHost.Content = TestPlayer;
        CameraPreview.StateChanged += OnPreviewStateChanged;
        SizeChanged += OnPageSizeChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        SubscribeToWindowStopped();
        _recordingService.RecordingFailed -= OnRecordingFailed;
        _recordingService.RecordingFailed += OnRecordingFailed;
        await PrepareVideoAsync();
    }

    protected override async void OnDisappearing()
    {
        _reviewRevision++;
        _videoSelectionRevision++;
        _reviewPlaybackPending = false;
        UnsubscribeFromWindowStopped();
        _recordingService.RecordingFailed -= OnRecordingFailed;
        TestPlayer.Stop();
        TestPlayer.Source = null;
        await StopRecordingSafelyAsync();
        base.OnDisappearing();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await StopRecordingSafelyAsync();
        await Shell.Current.GoToAsync("//ExperiencesPage");
    }

    private void OnConsentChanged(object? sender, CheckedChangedEventArgs e)
    {
        _consentConfirmed = e.Value;
        UpdateControls();
    }

    private async void OnStartClicked(object? sender, EventArgs e) => await BeginRecordingAsync(false);

    private async void OnCombinedTestClicked(object? sender, EventArgs e) => await BeginRecordingAsync(true);

    private void OnVideoSelectionChanged(object? sender, EventArgs e)
    {
        if (VideoPicker.SelectedItem is VideoOption video)
        {
            _localVideoPath = null;
            StatusLabel.Text = $"Geselecteerd: {video.Name}.";
        }
        UpdateControls();
    }

    private async void OnPickLocalVideoClicked(object? sender, EventArgs e)
    {
        if (_isSelectingVideo || _isPreparingVideo || _isStarting || _isRecording || _isReviewing || _stopTask is not null)
        {
            return;
        }

        _isSelectingVideo = true;
        var revision = ++_videoSelectionRevision;
        UpdateControls();
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Kies een MP4-video",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.Android] = new[] { "video/mp4" }
                })
            });
            if (file is null || revision != _videoSelectionRevision)
            {
                return;
            }
            if (!string.Equals(Path.GetExtension(file.FileName), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Kies een MP4-video.");
            }

            TestPlayer.Stop();
            TestPlayer.Source = null;
            _localVideoPath = null;
            var path = Path.Combine(FileSystem.CacheDirectory, "camera-poc-test-video.mp4");
            await using (var source = await file.OpenReadAsync())
            await using (var destination = File.Create(path))
            {
                await source.CopyToAsync(destination);
            }
            if (revision != _videoSelectionRevision)
            {
                return;
            }

            VideoPicker.SelectedIndex = -1;
            _localVideoPath = path;
            StatusLabel.Text = $"Lokale video geselecteerd: {file.FileName}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or NotSupportedException
            or PermissionException or System.Security.SecurityException
#if ANDROID
            or Java.Lang.Exception
#endif
            )
        {
            if (revision == _videoSelectionRevision)
            {
                StatusLabel.Text = $"Lokale video kiezen mislukt: {ex.Message}";
            }
        }
        finally
        {
            _isSelectingVideo = false;
            UpdateControls();
        }
    }

    private async Task BeginRecordingAsync(bool playVideo)
    {
        if (_isStarting || _isRecording || _isReviewing || _isSelectingVideo || _isPreparingVideo
            || _stopTask is not null || !_consentConfirmed)
        {
            return;
        }

        if (playVideo && _localVideoPath is null && VideoPicker.SelectedItem is not VideoOption)
        {
            StatusLabel.Text = "Kies eerst een video.";
            return;
        }

        _startCancellation = new CancellationTokenSource();
        _isStarting = true;
        FullscreenStatus.Text = string.Empty;
        UpdateControls();
        var task = StartRecordingAsync(playVideo, _startCancellation.Token);
        _startTask = task;
        try
        {
            await task;
        }
        finally
        {
            _startTask = null;
            _startCancellation.Dispose();
            _startCancellation = null;
            _isStarting = false;
            UpdateControls();
        }
    }

    private async Task StartRecordingAsync(bool playVideo, CancellationToken cancellationToken)
    {
        StatusLabel.Text = "Camera voorbereiden...";
        try
        {
#if ANDROID
            var permission = await Permissions.RequestAsync<Permissions.Camera>();
            if (permission != PermissionStatus.Granted)
            {
                StatusLabel.Text = "CAMERA-permissie geweigerd. Opname niet gestart.";
                return;
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (AudioCheck.IsChecked)
            {
                var microphone = await Permissions.RequestAsync<Permissions.Microphone>();
                if (microphone != PermissionStatus.Granted)
                {
                    StatusLabel.Text = "Microfoonpermissie geweigerd. Kies expliciet zonder geluid om verder te gaan.";
                    return;
                }
            }
#endif
            cancellationToken.ThrowIfCancellationRequested();
            if (playVideo)
            {
                if (_localVideoPath is { } localPath)
                {
                    if (!File.Exists(localPath))
                    {
                        throw new FileNotFoundException("De geselecteerde lokale video is niet meer beschikbaar.");
                    }
                    _storyVideoPath = localPath;
                }
                else if (VideoPicker.SelectedItem is VideoOption selected)
                {
                    _storyVideoPath = await _videoCatalog.CopyToAppDataAsync(selected);
                }
                else
                {
                    throw new InvalidOperationException("Kies eerst een video.");
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var sessionId = Guid.NewGuid();
            _activeSessionId = sessionId;
            if (PreviewCheck.IsChecked)
            {
                CameraPreview.Arm(sessionId);
            }
            var outputPath = ReactionRecordingTestNaming.CreateRecordingPath(
                FileSystem.AppDataDirectory, DateTimeOffset.UtcNow);
            var options = new ReactionRecordingOptions(
                AudioCheck.IsChecked ? ReactionRecordingMode.VideoWithAudio : ReactionRecordingMode.VideoOnly,
                MicrophoneConsent: AudioCheck.IsChecked && _consentConfirmed,
                Preview: PreviewCheck.IsChecked ? CameraPreview : null,
                PreviewConsent: PreviewCheck.IsChecked && _consentConfirmed);
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (PreviewCheck.IsChecked)
            {
                startup.CancelAfter(TimeSpan.FromSeconds(15));
            }
            var outcome = await _recordingService.StartRecordingAsync(sessionId, outputPath, startup.Token, options);
            if (PreviewCheck.IsChecked && startup.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                CameraPreview.RecordingStopped(sessionId);
                StatusLabel.Text = "Cameravoorbeeld starten duurde te lang; de opname wordt gestopt.";
                FullscreenStatus.Text = StatusLabel.Text;
                if (playVideo && _storyVideoPath is not null)
                {
                    StartCombinedPlayback();
                }
                var stopped = await _recordingService.StopRecordingAsync(sessionId);
                if (stopped.Status == ReactionRecordingStatus.Failed)
                {
                    StatusLabel.Text = $"Opname stoppen mislukt: {stopped.Error}";
                    FullscreenStatus.Text = StatusLabel.Text;
                }
                _activeSessionId = null;
                return;
            }
            if (outcome.Status != ReactionRecordingStatus.Started)
            {
                CameraPreview.RecordingStopped(sessionId);
                if (outcome.Status != ReactionRecordingStatus.Cancelled)
                {
                    _activeSessionId = null;
                }
                StatusLabel.Text = outcome.Status == ReactionRecordingStatus.Cancelled
                    ? "Opname starten geannuleerd."
                    : $"Opname niet gestart: {outcome.Error ?? outcome.Status.ToString()}";
                if (outcome.Status != ReactionRecordingStatus.Cancelled && playVideo && _storyVideoPath is not null)
                {
                    FullscreenStatus.Text = StatusLabel.Text;
                    StartCombinedPlayback();
                }
                return;
            }
            _activeRecordingPath = outcome.Path;
            _isRecording = true;
            UpdateControls();
            cancellationToken.ThrowIfCancellationRequested();
            StatusLabel.Text = AudioCheck.IsChecked ? "Opname gestart, met audio." : "Opname gestart, zonder audio.";

            if (_isRecordingPlayback)
            {
                TestPlayer.Stop();
                _isRecordingPlayback = false;
                _reviewPlaybackPending = false;
                TestPlayer.ShouldShowPlaybackControls = false;
                TestPlayer.Source = _storyVideoPath is null ? null : MediaSource.FromFile(_storyVideoPath);
            }

            if (playVideo && _storyVideoPath is not null)
            {
                StartCombinedPlayback();
            }
            else if (TestPlayer.Source is not null)
            {
                TestPlayer.Stop();
                TestPlayer.Play();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusLabel.Text = "Opname starten geannuleerd.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Opname niet gestart: {ex.Message}";
            if (_activeSessionId is { } sessionId)
            {
                try
                {
                    var stopped = await _recordingService.StopRecordingAsync(sessionId);
                    if (stopped.Status == ReactionRecordingStatus.Failed)
                    {
                        StatusLabel.Text += $" Stoppen mislukt: {stopped.Error}";
                    }
                }
                catch (Exception stopError)
                {
                    StatusLabel.Text += $" Stoppen mislukt: {stopError.Message}";
                }
                _activeSessionId = null;
                _isRecording = false;
                SetFullscreenTest(false);
            }
        }
    }

    private async void OnStopClicked(object? sender, EventArgs e)
    {
        await StopRecordingSafelyAsync();
    }

    private async void OnExitFullscreenClicked(object? sender, EventArgs e)
    {
        _combinedPlaybackPending = false;
        TestPlayer.Stop();
        SetFullscreenTest(false);
        await StopRecordingSafelyAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_isFullscreenTest)
        {
            OnExitFullscreenClicked(this, EventArgs.Empty);
            return true;
        }
        return base.OnBackButtonPressed();
    }

    private async void OnWindowStopped(object? sender, EventArgs e)
    {
        _reviewRevision++;
        _reviewPlaybackPending = false;
        _combinedPlaybackPending = false;
        TestPlayer.Stop();
        await StopRecordingSafelyAsync();
    }

    private async void OnViewRecordingClicked(object? sender, EventArgs e)
    {
        if (_isRecording || _isStarting || _isReviewing)
        {
            return;
        }

        _isReviewing = true;
        var revision = ++_reviewRevision;
        UpdateControls();
        try
        {
            var path = ReactionRecordingTestNaming.FindLatestRecording(FileSystem.AppDataDirectory);
            if (path is null)
            {
                StatusLabel.Text = "Er is nog geen opname beschikbaar.";
                return;
            }

            var (duration, size) = await Task.Run(() => InspectRecording(path));
            if (revision != _reviewRevision)
            {
                return;
            }

            TestPlayer.Stop();
            TestPlayer.Source = null;
            _isRecordingPlayback = true;
            _reviewPlaybackPending = true;
            TestPlayer.ShouldShowPlaybackControls = true;
            StatusLabel.Text = $"Opname: {duration:hh\\:mm\\:ss} · {size:N0} bytes";
            TestPlayer.Source = MediaSource.FromFile(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException
#if ANDROID
            or Java.Lang.Exception
#endif
            )
        {
            if (revision == _reviewRevision)
            {
                StatusLabel.Text = $"Opname kan niet worden bekeken: {ex.Message}";
            }
        }
        finally
        {
            _isReviewing = false;
            UpdateControls();
        }
    }

    private void OnTestPlayerMediaOpened(object? sender, EventArgs e)
    {
        if (_isFullscreenTest && _combinedPlaybackPending)
        {
            _combinedPlaybackPending = false;
            TestPlayer.Play();
        }
        else if (_isRecordingPlayback && _reviewPlaybackPending)
        {
            _reviewPlaybackPending = false;
            TestPlayer.Play();
        }
    }

    private async void OnTestPlayerMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        if (_isRecordingPlayback)
        {
            _reviewPlaybackPending = false;
            StatusLabel.Text = $"Opname afspelen mislukt: {e.ErrorMessage}";
        }
        else if (_isFullscreenTest)
        {
            await StopRecordingSafelyAsync();
            StatusLabel.Text = $"Video afspelen mislukt: {e.ErrorMessage}";
        }
    }

    private void OnRecordingFailed(object? sender, ReactionRecordingOutcome outcome)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (_activeSessionId != outcome.SessionId)
            {
                return;
            }
            await StopRecordingSafelyAsync();
            StatusLabel.Text = $"Opname mislukt: {outcome.Error}";
            FullscreenStatus.Text = StatusLabel.Text;
        });
    }

    private void StartCombinedPlayback()
    {
        var path = _storyVideoPath ?? throw new InvalidOperationException("Er is geen testvideo geselecteerd.");
        TestPlayer.Stop();
        TestPlayer.Source = null;
        _isRecordingPlayback = false;
        _reviewPlaybackPending = false;
        _combinedPlaybackPending = true;
        TestPlayer.ShouldShowPlaybackControls = false;
        SetFullscreenTest(true);
        TestPlayer.Source = MediaSource.FromFile(path);
    }

    private static (TimeSpan Duration, long Size) InspectRecording(string path)
    {
        var size = new FileInfo(path).Length;
        if (size == 0)
        {
            throw new InvalidDataException("Het opnamebestand is leeg.");
        }
#if ANDROID
        using var player = new Android.Media.MediaPlayer();
        try
        {
            player.SetDataSource(path);
            player.Prepare();
            if (player.VideoWidth <= 0 || player.VideoHeight <= 0 || player.Duration <= 0)
            {
                throw new InvalidDataException("Het bestand bevat geen bruikbare video.");
            }
            return (TimeSpan.FromMilliseconds(player.Duration), size);
        }
        finally
        {
            player.Release();
        }
#else
        throw new PlatformNotSupportedException("Opnames bekijken is alleen beschikbaar op Android.");
#endif
    }

    private void SubscribeToWindowStopped()
    {
        if (_isWindowSubscribed)
        {
            return;
        }
        if (Window is { } window)
        {
            window.Stopped += OnWindowStopped;
            _subscribedWindow = window;
            _isWindowSubscribed = true;
        }
    }

    private void UnsubscribeFromWindowStopped()
    {
        if (!_isWindowSubscribed)
        {
            return;
        }
        if (_subscribedWindow is { } window)
        {
            window.Stopped -= OnWindowStopped;
        }
        _subscribedWindow = null;
        _isWindowSubscribed = false;
    }

    private async Task PrepareVideoAsync()
    {
        _isPreparingVideo = true;
        UpdateControls();
        try
        {
            var videos = await _videoCatalog.LoadAsync();
            VideoPicker.ItemsSource = videos.ToList();
            VideoPicker.SelectedIndex = videos.Count > 0 ? 0 : -1;
            var video = videos.FirstOrDefault();
            if (video is null)
            {
                StatusLabel.Text = "Geen catalogusvideo beschikbaar. Kies een lokale MP4.";
                return;
            }

            var path = await _videoCatalog.CopyToAppDataAsync(video);
            _storyVideoPath = path;
            _isRecordingPlayback = false;
            TestPlayer.ShouldShowPlaybackControls = false;
            TestPlayer.Source = MediaSource.FromFile(path);
            StatusLabel.Text = $"Klaar voor toestemming: {video.Name}.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Video kon niet worden voorbereid: {ex.Message}";
        }

        finally
        {
            _isPreparingVideo = false;
            UpdateControls();
        }
    }

    private async Task StopRecordingSafelyAsync()
    {
        if (_stopTask is not null)
        {
            await _stopTask;
            return;
        }
        var task = StopRecordingCoreAsync();
        _stopTask = task;
        UpdateControls();
        try
        {
            await task;
        }
        finally
        {
            _stopTask = null;
            UpdateControls();
        }
    }

    private async Task StopRecordingCoreAsync()
    {
        _startCancellation?.Cancel();
        if (_activeSessionId is { } previewSessionId)
        {
            CameraPreview.RecordingStopped(previewSessionId);
        }
        if (_startTask is not null)
        {
            await _startTask;
        }
        try
        {
            if (_activeSessionId is { } sessionId)
            {
                var outcome = await _recordingService.StopRecordingAsync(sessionId);
                if (outcome.Status == ReactionRecordingStatus.Completed)
                {
                    _activeRecordingPath = outcome.Path;
                    StatusLabel.Text = $"Opname opgeslagen: {outcome.Path}";
                    FullscreenStatus.Text = "Opname opgeslagen. De video speelt verder.";
                }
                else if (outcome.Status != ReactionRecordingStatus.Cancelled)
                {
                    StatusLabel.Text = $"Opname kon niet veilig worden gestopt: {outcome.Error ?? outcome.Status.ToString()}";
                    FullscreenStatus.Text = StatusLabel.Text;
                }
            }
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Opname kon niet veilig worden gestopt: {ex.Message}";
            FullscreenStatus.Text = StatusLabel.Text;
        }
        finally
        {
            _isRecording = false;
            _activeSessionId = null;
            _activeRecordingPath = null;
            ConsentCheck.IsChecked = false;
            UpdateControls();
        }
    }

    private void SetFullscreenTest(bool enabled)
    {
        if (_isFullscreenTest == enabled)
        {
            return;
        }
        _isFullscreenTest = enabled;
        PageControls.IsVisible = !enabled;
        FullscreenControls.IsVisible = enabled;
        UpdatePreviewLayout();
#if ANDROID
        if (Platform.CurrentActivity is MainActivity activity)
        {
            activity.SetVideoMode(enabled);
            activity.SetPlaybackScreenOn(enabled);
        }
#endif
    }

    private void UpdateControls()
    {
        var idle = !_isStarting && !_isRecording && !_isReviewing && !_isSelectingVideo
            && !_isPreparingVideo && _stopTask is null;
        StartButton.IsEnabled = _consentConfirmed && idle;
        CombinedTestButton.IsEnabled = _consentConfirmed && idle
            && (_localVideoPath is not null || VideoPicker.SelectedItem is VideoOption);
        VideoPicker.IsEnabled = idle;
        ConsentCheck.IsEnabled = idle;
        PreviewCheck.IsEnabled = idle;
        AudioCheck.IsEnabled = idle;
        PickLocalVideoButton.IsEnabled = idle;
        StopButton.IsEnabled = (_isStarting || _isRecording) && _stopTask is null;
        ViewRecordingButton.IsEnabled = idle;
        FullscreenRecordingControls.IsVisible = _isRecording;
    }

    private void OnPageSizeChanged(object? sender, EventArgs e) => UpdatePreviewLayout();

    private void OnPreviewStateChanged(object? sender, EventArgs e)
    {
        UpdatePreviewLayout();
        if (CameraPreview.Error is { } error)
        {
            StatusLabel.Text = error;
            FullscreenStatus.Text = error;
        }
    }

    private void UpdatePreviewLayout()
    {
        var width = Math.Max(1, Width * 0.2);
        PreviewFrame.WidthRequest = width;
        PreviewFrame.HeightRequest = width * 0.75;
        var visible = _isFullscreenTest && CameraPreview.IsRecordingActive;
        PreviewFrame.Opacity = visible ? 1 : 0;
        FullscreenRecordingControls.TranslationY = visible ? width * 0.75 + 8 : 0;
    }
}
