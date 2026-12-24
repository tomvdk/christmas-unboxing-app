using ChristmasBox.Services;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;

namespace ChristmasBox.Views;

public partial class CameraRecordingTestPage : ContentPage
{
    private readonly IReactionRecordingTestService _recordingService;
    private readonly IVideoCatalogService _videoCatalog;
    private string? _activeRecordingPath;
    private string? _storyVideoPath;
    private bool _isRecording;
    private bool _isStarting;
    private bool _consentConfirmed;
    private bool _isWindowSubscribed;
    private bool _isReviewing;
    private bool _isRecordingPlayback;
    private bool _reviewPlaybackPending;
    private int _reviewRevision;

    public CameraRecordingTestPage(
        IReactionRecordingTestService recordingService,
        IVideoCatalogService videoCatalog)
    {
        InitializeComponent();
        _recordingService = recordingService;
        _videoCatalog = videoCatalog;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        SubscribeToWindowStopped();
        await PrepareVideoAsync();
    }

    protected override async void OnDisappearing()
    {
        _reviewRevision++;
        _reviewPlaybackPending = false;
        UnsubscribeFromWindowStopped();
        await StopRecordingSafelyAsync();
        TestPlayer.Stop();
        TestPlayer.Source = null;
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

    private async void OnStartClicked(object? sender, EventArgs e)
    {
        if (_isStarting || _isRecording || _isReviewing || !_consentConfirmed)
        {
            return;
        }

        _isStarting = true;
        UpdateControls();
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
#endif

            _activeRecordingPath = await _recordingService.StartRecordingAsync();
            _isRecording = true;
            StatusLabel.Text = "Opnemen: geen audio. CameraX start...";

            if (_isRecordingPlayback)
            {
                TestPlayer.Stop();
                _isRecordingPlayback = false;
                _reviewPlaybackPending = false;
                TestPlayer.ShouldShowPlaybackControls = false;
                TestPlayer.Source = _storyVideoPath is null ? null : MediaSource.FromFile(_storyVideoPath);
            }

            if (TestPlayer.Source is not null)
            {
                TestPlayer.Stop();
                await TestPlayer.SeekTo(TimeSpan.Zero);
                TestPlayer.Play();
            }
        }
        catch (Exception ex)
        {
            _isRecording = false;
            _activeRecordingPath = null;
            StatusLabel.Text = $"Opname niet gestart: {ex.Message}";
        }
        finally
        {
            _isStarting = false;
            UpdateControls();
        }
    }

    private async void OnStopClicked(object? sender, EventArgs e)
    {
        await StopRecordingSafelyAsync();
    }

    private async void OnWindowStopped(object? sender, EventArgs e)
    {
        _reviewRevision++;
        _reviewPlaybackPending = false;
        await StopRecordingSafelyAsync();
        TestPlayer.Stop();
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
        if (_isRecordingPlayback && _reviewPlaybackPending)
        {
            _reviewPlaybackPending = false;
            TestPlayer.Play();
        }
    }

    private void OnTestPlayerMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        if (_isRecordingPlayback)
        {
            _reviewPlaybackPending = false;
            StatusLabel.Text = $"Opname afspelen mislukt: {e.ErrorMessage}";
        }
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
            _isWindowSubscribed = true;
        }
    }

    private void UnsubscribeFromWindowStopped()
    {
        if (!_isWindowSubscribed)
        {
            return;
        }
        if (Window is { } window)
        {
            window.Stopped -= OnWindowStopped;
        }
        _isWindowSubscribed = false;
    }

    private async Task PrepareVideoAsync()
    {
        try
        {
            var videos = await _videoCatalog.LoadAsync();
            var video = videos.FirstOrDefault();
            if (video is null)
            {
                StatusLabel.Text = "Geen MP4 beschikbaar. Voeg eerst een eigen video toe.";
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

        try
        {
            await _recordingService.InitializeAsync();
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"CameraX kon niet worden voorbereid: {ex.Message}";
        }

        UpdateControls();
    }

    private async Task StopRecordingSafelyAsync()
    {
        if (!_isRecording)
        {
            return;
        }

        try
        {
            var path = await _recordingService.StopRecordingAsync();
            _activeRecordingPath = path;
            StatusLabel.Text = $"Opname opgeslagen: {path}";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Opname kon niet veilig worden gestopt: {ex.Message}";
        }
        finally
        {
            _isRecording = false;
            _activeRecordingPath = null;
            UpdateControls();
        }
    }

    private void UpdateControls()
    {
        StartButton.IsEnabled = _consentConfirmed && !_isStarting && !_isRecording && !_isReviewing;
        StopButton.IsEnabled = _isRecording;
        ViewRecordingButton.IsEnabled = !_isStarting && !_isRecording && !_isReviewing;
    }
}
