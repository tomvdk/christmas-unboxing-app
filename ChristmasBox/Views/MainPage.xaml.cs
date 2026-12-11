using System.ComponentModel;
using ChristmasBox.ViewModels;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Views;

public partial class MainPage : ContentPage
{
    private const string VideoFileName = "Avicii.mp4";

    private readonly MainViewModel _viewModel;
    private readonly ILogger<MainPage> _logger;
    private Task? _videoPreparation;
    private MediaElement? _videoPlayer;
    private bool _isActive;
    private bool _isMediaOpened;
    private bool _hasStartedForCurrentOpening;

    public MainPage(MainViewModel viewModel, ILogger<MainPage> logger)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isActive = true;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Window.Stopped += OnWindowStopped;

        ApplyVideoState();
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        await EnsureVideoPreparedAsync();
        ApplyVideoState();
    }

    private async Task EnsureVideoPreparedAsync()
    {
        try
        {
            if (_videoPlayer is null)
            {
                var template = (DataTemplate)Resources["VideoTemplate"];
                _videoPlayer = (MediaElement)template.CreateContent();
                VideoHost.Content = _videoPlayer;
            }

            _videoPreparation ??= PrepareVideoAsync();
            await _videoPreparation;
        }
        catch (Exception ex)
        {
            _videoPreparation = null;
            _logger.LogError(ex, "De lokale video kon niet worden voorbereid.");
            _viewModel.ReportPlaybackFailure(ex.Message);
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.ResetToWaiting();
        _videoPlayer?.Stop();
        SetVideoMode(false);
        _isActive = false;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        Window.Stopped -= OnWindowStopped;
        base.OnDisappearing();
    }

    private async Task PrepareVideoAsync()
    {
        // FromFile vereist een fysiek pad; een MauiAsset is geen los bestand.
        var videoPath = Path.Combine(FileSystem.AppDataDirectory, VideoFileName);
        await using (var source = await FileSystem.OpenAppPackageFileAsync(VideoFileName))
        await using (var destination = File.Create(videoPath))
        {
            await source.CopyToAsync(destination);
        }

        var player = _videoPlayer ?? throw new InvalidOperationException("De videospeler is niet aangemaakt.");
        player.Source = MediaSource.FromFile(videoPath);
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsVideoVisible))
        {
            ApplyVideoState();
            if (_viewModel.IsVideoVisible && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                await EnsureVideoPreparedAsync();
                ApplyVideoState();
            }
        }
    }

    private void ApplyVideoState()
    {
        if (!_isActive)
        {
            return;
        }

        if (!_viewModel.IsVideoVisible)
        {
            var wasPlaying = _hasStartedForCurrentOpening;
            _hasStartedForCurrentOpening = false;
            // Op Android voert MediaElement.Stop ook SeekTo(0) uit.
            _videoPlayer?.Stop();
            SetVideoMode(false);
            if (wasPlaying)
            {
                _logger.LogInformation("Video gestopt en gereset naar positie {Position}.", _videoPlayer?.Position);
            }
            return;
        }

        if (_hasStartedForCurrentOpening)
        {
            return;
        }

        SetVideoMode(true);
        if (_isMediaOpened && _videoPlayer is not null)
        {
            _hasStartedForCurrentOpening = true;
            _videoPlayer.Stop();
            _logger.LogInformation("Video starten vanaf positie {Position}.", _videoPlayer.Position);
            _videoPlayer.Play();
        }
    }

    private void OnMediaOpened(object? sender, EventArgs e)
    {
        _isMediaOpened = true;
        ApplyVideoState();
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        // De laatste frame blijft zichtbaar tot BOX_CLOSED; niet automatisch herhalen.
        SetKeepScreenOn(false);
        _logger.LogInformation("Video afgelopen; wachten op BOX_CLOSED.");
    }

    private void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _isMediaOpened = false;
        _videoPreparation = null;
        _logger.LogError("Video afspelen mislukt: {Error}", e.ErrorMessage);
        _viewModel.ReportPlaybackFailure(e.ErrorMessage);
    }

    private void OnWindowStopped(object? sender, EventArgs e)
    {
        _viewModel.ResetToWaiting();
    }

    private void SetVideoMode(bool enabled)
    {
#if ANDROID
        GetActivity().SetVideoMode(enabled);
#endif
        if (_videoPlayer is not null)
        {
            _videoPlayer.ShouldKeepScreenOn = enabled;
        }
    }

    private void SetKeepScreenOn(bool enabled)
    {
#if ANDROID
        GetActivity().SetPlaybackScreenOn(enabled);
#endif
        if (_videoPlayer is not null)
        {
            _videoPlayer.ShouldKeepScreenOn = enabled;
        }
    }

#if ANDROID
    private static MainActivity GetActivity() =>
        Platform.CurrentActivity as MainActivity
        ?? throw new InvalidOperationException("De Android MainActivity is niet beschikbaar.");
#endif
}
