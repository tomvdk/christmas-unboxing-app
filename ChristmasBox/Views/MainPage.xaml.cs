using System.ComponentModel;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Views;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private readonly ILogger<MainPage> _logger;
    private readonly IVideoCatalogService _videoCatalogService;
    private readonly SemaphoreSlim _videoPreparationLock = new(1, 1);
    private readonly SemaphoreSlim _confirmationLock = new(1, 1);
    private MediaElement? _videoPlayer;
    private string? _preparedVideoFileName;
    private bool _isActive;
    private bool _isMediaOpened;
    private bool _hasStartedForCurrentOpening;
    private CancellationTokenSource? _confirmationCancellation;

    public MainPage(
        MainViewModel viewModel,
        ILogger<MainPage> logger,
        IVideoCatalogService videoCatalogService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        _videoCatalogService = videoCatalogService;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isActive = true;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.BoxClosed += OnBoxClosed;
        Window.Stopped += OnWindowStopped;

        ApplyVideoState();
        await _viewModel.LoadVideosAsync();
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        await EnsureVideoPreparedAsync();
        ApplyVideoState();
    }

    private async Task EnsureVideoPreparedAsync()
    {
        await _videoPreparationLock.WaitAsync();
        try
        {
            var video = _viewModel.SelectedVideo;
            if (video is null || _preparedVideoFileName == video.FileName)
            {
                return;
            }

            if (_videoPlayer is null)
            {
                var template = (DataTemplate)Resources["VideoTemplate"];
                _videoPlayer = (MediaElement)template.CreateContent();
                VideoHost.Content = _videoPlayer;
            }

            _videoPlayer.Stop();
            _isMediaOpened = false;
            _hasStartedForCurrentOpening = false;
            _viewModel.SetVideoPrepared(false);

            var videoPath = await _videoCatalogService.CopyToAppDataAsync(video);
            if (_viewModel.SelectedVideo != video)
            {
                return;
            }

            _videoPlayer.Source = MediaSource.FromFile(videoPath);
            _preparedVideoFileName = video.FileName;
            _viewModel.ReportVideoPrepared(video);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "De geselecteerde video kon niet worden voorbereid.");
            _viewModel.ReportPlaybackFailure(ex.Message);
        }
        finally
        {
            _videoPreparationLock.Release();
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.ResetToWaiting();
        _viewModel.CancelReadyMode();
        _videoPlayer?.Stop();
        SetPresentationMode(false, false);
        _isActive = false;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.BoxClosed -= OnBoxClosed;
        _confirmationCancellation?.Cancel();
        Window.Stopped -= OnWindowStopped;
        base.OnDisappearing();
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedVideo))
        {
            _isMediaOpened = false;
            _preparedVideoFileName = null;
            if (_isActive && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                await EnsureVideoPreparedAsync();
            }
        }

        if (e.PropertyName == nameof(MainViewModel.IsVideoVisible))
        {
            if (_viewModel.IsVideoVisible)
            {
                _confirmationCancellation?.Cancel();
            }
            ApplyVideoState();
            if (_viewModel.IsVideoVisible && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                await EnsureVideoPreparedAsync();
                ApplyVideoState();
            }
        }

        if (e.PropertyName == nameof(MainViewModel.IsReadyForBoxing))
        {
            ApplyVideoState();
            if (_viewModel.IsReadyForBoxing)
            {
                await PlayConfirmationAsync();
            }
            else
            {
                _confirmationCancellation?.Cancel();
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
            SetPresentationMode(_viewModel.IsReadyForBoxing, _viewModel.IsReadyForBoxing);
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

        SetPresentationMode(true, true);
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
        _preparedVideoFileName = null;
        _logger.LogError("Video afspelen mislukt: {Error}", e.ErrorMessage);
        _viewModel.ReportPlaybackFailure(e.ErrorMessage);
    }

    private void OnWindowStopped(object? sender, EventArgs e)
    {
        _confirmationCancellation?.Cancel();
        _viewModel.ResetToWaiting();
        _viewModel.CancelReadyMode();
    }

    private async void OnBoxClosed(object? sender, EventArgs e)
    {
        await PlayConfirmationAsync();
    }

    private async Task PlayConfirmationAsync()
    {
        if (!_isActive)
        {
            return;
        }

#if ANDROID
        _confirmationCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _confirmationCancellation = cancellation;
        try
        {
            await _confirmationLock.WaitAsync(cancellation.Token);
            try
            {
                using var tone = new Android.Media.ToneGenerator(Android.Media.Stream.Music, 100);
                try
                {
                    for (var beep = 0; beep < 3; beep++)
                    {
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (!tone.StartTone(Android.Media.Tone.PropBeep, 150))
                        {
                            throw new InvalidOperationException("De bevestigingstoon kon niet worden gestart.");
                        }

                        await Task.Delay(150, cancellation.Token);
                        tone.StopTone();
                        if (beep < 2)
                        {
                            await Task.Delay(300, cancellation.Token);
                        }
                    }
                }
                finally
                {
                    tone.StopTone();
                    tone.Release();
                }
            }
            finally
            {
                _confirmationLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Een nieuw signaal, playback of verlaten van het scherm stopt de reeks.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "De drie bevestigingsbiepjes afspelen mislukt.");
        }
        finally
        {
            if (_confirmationCancellation == cancellation)
            {
                _confirmationCancellation = null;
            }
        }
#endif
    }

    private void SetVideoMode(bool enabled)
    {
#if ANDROID
        GetActivity().SetVideoMode(enabled);
#endif
    }

    private void SetPresentationMode(bool fullScreen, bool keepScreenOn)
    {
#if ANDROID
        GetActivity().SetPlaybackOrientation(fullScreen ? _viewModel.SelectedPlaybackOrientation : null);
#endif
        SetVideoMode(fullScreen);
        SetKeepScreenOn(keepScreenOn);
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
