using System.ComponentModel;
using ChristmasBox.Controls;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace ChristmasBox.Views;

public partial class MainPage : ContentPage
{
    private const string ChoiceRevealAnimation = "ChoiceReveal";
    private const uint ChoiceRevealDuration = 420;
    private readonly MainViewModel _viewModel;
    private readonly ExperienceWizardViewModel _wizardViewModel;
    private readonly ILogger<MainPage> _logger;
    private readonly IVideoCatalogService _videoCatalogService;
    private readonly IServiceProvider _services;
    private readonly SemaphoreSlim _videoPreparationLock = new(1, 1);
    private readonly SemaphoreSlim _confirmationLock = new(1, 1);
    private MediaElement? _videoPlayer;
    private MediaElement? _previewPlayer;
    private string? _preparedVideoFileName;
    private bool _isActive;
    private bool _isMediaOpened;
    private bool _hasStartedForCurrentOpening;
    private CancellationTokenSource? _confirmationCancellation;
    private CancellationTokenSource? _importCancellation;
    private CancellationTokenSource? _endingTransitionCancellation;
    private Task? _initialPageLoad;
    private bool? _isCompactWizard;
    private VisualElement[] _revealingChoices = [];
#if ANDROID
    private readonly WizardSwipeTracker _wizardSwipe = new();
    private bool _isWizardTransitioning;
    private int _wizardTransitionRevision;
#endif

    public MainPage(
        MainViewModel viewModel,
        ExperienceWizardViewModel wizardViewModel,
        ILogger<MainPage> logger,
        IVideoCatalogService videoCatalogService,
        IServiceProvider services)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _wizardViewModel = wizardViewModel;
        _logger = logger;
        _videoCatalogService = videoCatalogService;
        _services = services;
        SummaryPreviewContainer.SizeChanged += OnSummaryPreviewSizeChanged;
        Resources["VideoTemplate"] = new DataTemplate(() =>
        {
            var player = new MediaElement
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
            player.MediaOpened += OnMediaOpened;
            player.MediaEnded += OnMediaEnded;
            player.MediaFailed += OnMediaFailed;
            return player;
        });
        Resources["PreviewTemplate"] = new DataTemplate(() =>
        {
            var player = new MediaElement
            {
                AndroidViewType = AndroidViewType.TextureView,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                Aspect = Aspect.AspectFit,
                ShouldShowPlaybackControls = true,
                ShouldAutoPlay = false,
                ShouldLoopPlayback = false,
                ShouldMute = false,
                ShouldKeepScreenOn = false
            };
            player.MediaFailed += OnPreviewMediaFailed;
            return player;
        });
        BindingContext = wizardViewModel;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var isCompact = width > height;
        if (_isCompactWizard == isCompact)
        {
            return;
        }

        _isCompactWizard = isCompact;
#if ANDROID
        if (_isWizardTransitioning)
        {
            CancelWizardTransition();
        }
#endif
        WizardLayout.Padding = isCompact ? new Thickness(14, 8, 14, 8) : new Thickness(22, 20, 22, 18);
        WizardLayout.RowSpacing = isCompact ? 6 : 14;
        WizardHeader.Spacing = isCompact ? 2 : 5;
        WizardBrand.FontSize = isCompact ? 20 : 28;
        WizardTagline.IsVisible = !isCompact;
        WizardStepTitle.FontSize = isCompact ? 20 : 25;
        WizardStepDescription.IsVisible = !isCompact;
        SummaryCardGrid.RowDefinitions[0].Height = new GridLength(isCompact ? 150 : 240);
        SummaryPreviewText.Padding = new Thickness(isCompact ? 8 : 24);
        SummaryPreviewText.Spacing = isCompact ? 4 : 10;
        SummaryPreviewTitle.FontSize = isCompact ? 21 : 26;
        SummaryPreviewMessage.FontSize = isCompact ? 13 : 15;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _isActive = true;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _wizardViewModel.PropertyChanged += OnWizardViewModelPropertyChanged;
        _viewModel.BoxClosed += OnBoxClosed;
#if ANDROID
        GetActivity().TouchDispatched += OnWizardTouchDispatched;
#endif
        Window.Stopped += OnWindowStopped;
        Window.Resumed += OnWindowResumed;

        _viewModel.RefreshConnection();
        ApplyVideoState();
        RevealChoices();
        if (_initialPageLoad is not { IsCompleted: false })
        {
            _initialPageLoad = InitializePageAsync();
        }
    }

    private async Task InitializePageAsync()
    {
        await _viewModel.LoadVideosAsync();
        if (!_isActive || !OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        await EnsureVideoPreparedAsync();
        if (_isActive)
        {
            ApplyVideoState();
        }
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
            if (_previewPlayer is null)
            {
                var template = (DataTemplate)Resources["PreviewTemplate"];
                _previewPlayer = (MediaElement)template.CreateContent();
                PreviewHost.Content = _previewPlayer;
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
            ApplyPreviewState();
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
        CancelChoiceReveal();
        _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
        CancelEndingTransition();
        _viewModel.ResetToWaiting();
        _viewModel.CancelReadyMode();
        _videoPlayer?.Stop();
        _previewPlayer?.Stop();
        if (_previewPlayer is not null)
        {
            _previewPlayer.Source = null;
        }
#if ANDROID
        GetActivity().TouchDispatched -= OnWizardTouchDispatched;
        _wizardSwipe.Cancel();
        CancelWizardTransition();
        GetActivity().CancelPortraitReturn();
#endif
        SetPresentationMode(false, false);
        _isActive = false;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _wizardViewModel.PropertyChanged -= OnWizardViewModelPropertyChanged;
        _viewModel.BoxClosed -= OnBoxClosed;
        _confirmationCancellation?.Cancel();
        _importCancellation?.Cancel();
        Window.Stopped -= OnWindowStopped;
        Window.Resumed -= OnWindowResumed;
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
#if ANDROID
        CancelWizardTransition();
        _wizardSwipe.Cancel();
#endif
        _wizardViewModel.HandleBack();
        return true;
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentState))
        {
            if (_viewModel.CurrentState != BoxState.FadingToEnding)
            {
                CancelEndingTransition();
            }
            ApplyVideoState();
        }

        if (e.PropertyName == nameof(MainViewModel.SelectedVideo))
        {
            _isMediaOpened = false;
            _preparedVideoFileName = null;
            _videoPlayer?.Stop();
            _previewPlayer?.Stop();
            if (_videoPlayer is not null)
            {
                _videoPlayer.Source = null;
            }
            if (_previewPlayer is not null)
            {
                _previewPlayer.Source = null;
            }
            if (_isActive && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                await EnsureVideoPreparedAsync();
            }
        }

        if (e.PropertyName == nameof(MainViewModel.SelectedPlaybackOrientation))
        {
            UpdateSummaryPreviewSize();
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

    private void OnWizardViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExperienceWizardViewModel.CurrentStep))
        {
            RevealChoices();
        }

        if (e.PropertyName == nameof(ExperienceWizardViewModel.IsEndingPreviewVisible))
        {
            var isPreviewVisible = _wizardViewModel.IsEndingPreviewVisible;
            SetPresentationMode(isPreviewVisible, isPreviewVisible,
                returnToPortrait: !isPreviewVisible
                    && _viewModel.SelectedPlaybackOrientation == PlaybackOrientation.Landscape);
        }
    }

    private void RevealChoices()
    {
        CancelChoiceReveal();
        if (!_isActive)
        {
            return;
        }

        var choices = _wizardViewModel.CurrentStep switch
        {
            WizardStep.Occasion => OccasionChoices,
            WizardStep.Mood => MoodChoices,
            _ => null
        };
        if (choices is null)
        {
            return;
        }

        var items = choices.Children.OfType<VisualElement>().ToArray();
        if (items.Length == 0)
        {
            return;
        }

        _revealingChoices = items;
        var animation = new Animation();
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index];
            item.Opacity = 0;
            item.TranslationY = 16;
            item.InputTransparent = true;
            animation.Add((double)index / items.Length, (double)(index + 1) / items.Length,
                new Animation(progress =>
                {
                    item.Opacity = Easing.CubicInOut.Ease(progress);
                    item.TranslationY = 16 * (1 - Easing.CubicOut.Ease(progress));
                    if (progress >= 1)
                    {
                        item.InputTransparent = false;
                    }
                }, 0, 1, Easing.Linear));
        }

        animation.Commit(this, ChoiceRevealAnimation, rate: 16,
            length: ChoiceRevealDuration * (uint)items.Length,
            finished: (_, _) =>
            {
                if (ReferenceEquals(_revealingChoices, items))
                {
                    RestoreChoiceAppearance();
                }
            });
    }

    private void CancelChoiceReveal()
    {
        this.AbortAnimation(ChoiceRevealAnimation);
        RestoreChoiceAppearance();
    }

    private void RestoreChoiceAppearance()
    {
        foreach (var item in _revealingChoices)
        {
            item.Opacity = 1;
            item.TranslationY = 0;
            item.InputTransparent = false;
        }
        _revealingChoices = [];
    }

    private void OnSummaryPreviewSizeChanged(object? sender, EventArgs e) => UpdateSummaryPreviewSize();

    private void UpdateSummaryPreviewSize()
    {
        var availableWidth = SummaryPreviewContainer.Width;
        var availableHeight = SummaryPreviewContainer.Height;
        var display = DeviceDisplay.Current.MainDisplayInfo;
        if (availableWidth <= 0 || availableHeight <= 0 || display.Width <= 0 || display.Height <= 0)
        {
            return;
        }

        var shortSide = Math.Min(display.Width, display.Height);
        var longSide = Math.Max(display.Width, display.Height);
        var aspectRatio = _viewModel.SelectedPlaybackOrientation == PlaybackOrientation.Portrait
            ? shortSide / longSide
            : longSide / shortSide;
        var width = Math.Min(availableWidth, availableHeight * aspectRatio);
        SummaryArtworkViewport.WidthRequest = width;
        SummaryArtworkViewport.HeightRequest = width / aspectRatio;
    }

    private void ApplyVideoState()
    {
        if (!_isActive)
        {
            return;
        }
        ApplyPreviewState();
#if ANDROID
        GetActivity().SetPlaybackBrightness(!_viewModel.IsReadyForBoxing ? null
            : _viewModel.CurrentState == BoxState.Waiting ? 0f : 0.8f);
#endif

        if (_viewModel.IsEndingVisible && !_viewModel.IsVideoVisible)
        {
            SetPresentationMode(true, true);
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

    private void ApplyPreviewState()
    {
        if (_previewPlayer is null)
        {
            return;
        }
        if (!_isActive || !_viewModel.IsStatusVisible)
        {
            _previewPlayer.Stop();
            _previewPlayer.Source = null;
        }
        else if (_previewPlayer.Source != _videoPlayer?.Source)
        {
            _previewPlayer.Source = _videoPlayer?.Source;
        }
    }

    private async void OnMediaEnded(object? sender, EventArgs e)
    {
        if (!_isActive || !_hasStartedForCurrentOpening || !ReferenceEquals(sender, _videoPlayer))
        {
            return;
        }
        if (!_viewModel.TryBeginEndingTransition(out var playbackRevision))
        {
            _logger.LogDebug("Video-einde genegeerd in toestand {State}.", _viewModel.CurrentState);
            return;
        }

        CancelEndingTransition();
        using var cancellation = new CancellationTokenSource();
        _endingTransitionCancellation = cancellation;
        try
        {
            SetPresentationMode(true, true);
            _logger.LogInformation("Video natuurlijk afgelopen; overgang naar het eindscherm.");
            var wasCancelled = await VideoHost.FadeToAsync(0, 500, Easing.CubicInOut);
            if (!wasCancelled && !cancellation.IsCancellationRequested && _isActive)
            {
                _viewModel.CompleteEndingTransition(playbackRevision);
            }
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "De overgang naar het eindscherm is mislukt.");
            if (!cancellation.IsCancellationRequested && _isActive)
            {
                _viewModel.ReportPlaybackFailure($"Overgang naar eindscherm mislukt: {ex.Message}");
            }
        }
        finally
        {
            if (_endingTransitionCancellation == cancellation)
            {
                _endingTransitionCancellation = null;
            }
        }
    }

    private void CancelEndingTransition()
    {
        _endingTransitionCancellation?.Cancel();
        VideoHost.CancelAnimations();
        VideoHost.Opacity = 1;
    }

    private void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _isMediaOpened = false;
        _preparedVideoFileName = null;
        _logger.LogError("Video afspelen mislukt: {Error}", e.ErrorMessage);
        _viewModel.ReportPlaybackFailure(e.ErrorMessage);
    }

    private void OnPreviewMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _logger.LogError("Videopreview mislukt: {Error}", e.ErrorMessage);
        _viewModel.StatusText = $"Videovoorbeeld afspelen mislukt: {e.ErrorMessage}";
    }

    private void OnWindowStopped(object? sender, EventArgs e)
    {
        CancelChoiceReveal();
#if ANDROID
        CancelWizardTransition();
#endif
        _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
        _wizardViewModel.SavePersonalMessage();
        CancelEndingTransition();
        _confirmationCancellation?.Cancel();
        _previewPlayer?.Stop();
        _importCancellation?.Cancel();
        _viewModel.ResetToWaiting();
        _viewModel.CancelReadyMode();
    }

    private void OnWindowResumed(object? sender, EventArgs e) => _viewModel.RefreshConnection();

    private async void OnChooseDeviceClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.CanSelectVideo)
        {
            return;
        }
        _viewModel.IsBusy = true;
        try
        {
            await Navigation.PushModalAsync(_services.GetRequiredService<DeviceSelectionPage>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Apparaatselectie openen mislukt.");
            _viewModel.StatusText = $"Apparaatselectie mislukt: {ex.Message}";
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
    }

    private async void OnImportVideoClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.CanSelectVideo)
        {
            return;
        }
        _viewModel.IsBusy = true;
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
            if (file is null)
            {
                return;
            }
            if (!string.Equals(Path.GetExtension(file.FileName), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Kies een MP4-video. H.264 met AAC is aanbevolen.");
            }
            var name = await DisplayPromptAsync("Eigen video", "Welke naam moet in de lijst verschijnen?",
                "Importeren", "Annuleren", initialValue: Path.GetFileNameWithoutExtension(file.FileName));
            if (name is null || !_isActive)
            {
                return;
            }
            using var cancellation = new CancellationTokenSource();
            _importCancellation = cancellation;
            _viewModel.IsImporting = true;
            _viewModel.ImportProgress = 0;
            _viewModel.ImportStatus = "Video openen…";
            var progress = new Progress<VideoImportProgress>(value =>
            {
                if (_importCancellation == cancellation && !cancellation.IsCancellationRequested)
                {
                    _viewModel.ImportProgress = value.Fraction;
                    _viewModel.ImportStatus = value.Description;
                }
            });
            await using var source = await file.OpenReadAsync();
            var video = await _videoCatalogService.ImportAsync(source, name, progress, cancellation.Token);
            _viewModel.Videos.Add(video);
            _viewModel.SelectedVideo = video;
            _viewModel.StatusText = $"'{video.Name}' is geïmporteerd en geselecteerd.";
        }
        catch (OperationCanceledException) when (_importCancellation?.IsCancellationRequested == true)
        {
            _viewModel.StatusText = "Video-import geannuleerd.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Eigen video importeren mislukt.");
            _viewModel.StatusText = $"Video-import mislukt: {ex.Message}";
        }
        finally
        {
            _importCancellation = null;
            _viewModel.IsImporting = false;
            _viewModel.IsBusy = false;
        }
    }

    private void OnCancelImportClicked(object? sender, EventArgs e) => _importCancellation?.Cancel();

    private async void OnRenameVideoClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.CanManageOwnVideo || _viewModel.SelectedVideo is not { } video)
        {
            return;
        }
        _viewModel.IsBusy = true;
        try
        {
            var name = await DisplayPromptAsync("Video hernoemen", "Nieuwe weergavenaam:",
                "Opslaan", "Annuleren", initialValue: video.Name);
            if (name is null)
            {
                return;
            }
            var renamed = await _videoCatalogService.RenameAsync(video, name);
            var index = _viewModel.Videos.IndexOf(video);
            _viewModel.Videos[index] = renamed;
            _viewModel.SelectedVideo = renamed;
            _viewModel.StatusText = "Videonaam opgeslagen.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Eigen video hernoemen mislukt.");
            _viewModel.StatusText = $"Hernoemen mislukt: {ex.Message}";
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
    }

    private async void OnDeleteVideoClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.CanManageOwnVideo || _viewModel.SelectedVideo is not { } video)
        {
            return;
        }
        _viewModel.IsBusy = true;
        try
        {
            if (!await DisplayAlertAsync("Eigen video verwijderen",
                $"'{video.Name}' uit de app verwijderen? Het oorspronkelijke bestand blijft behouden.",
                "Verwijderen", "Annuleren"))
            {
                return;
            }
            _viewModel.SelectedVideo = null;
            await _videoPreparationLock.WaitAsync();
            try
            {
                await _videoCatalogService.DeleteAsync(video);
                _viewModel.Videos.Remove(video);
            }
            finally
            {
                _videoPreparationLock.Release();
            }
            _viewModel.StatusText = "Eigen video verwijderd.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Eigen video verwijderen mislukt.");
            await _viewModel.LoadVideosAsync(reload: true);
            _viewModel.StatusText = $"Verwijderen mislukt: {ex.Message}";
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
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

    private void SetPresentationMode(bool fullScreen, bool keepScreenOn, bool returnToPortrait = false)
    {
#if ANDROID
        if (returnToPortrait)
        {
            GetActivity().ReturnToPortraitAfterPreview();
        }
        else
        {
            GetActivity().SetPlaybackOrientation(fullScreen ? _viewModel.SelectedPlaybackOrientation : null);
        }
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
    private async void OnWizardTouchDispatched(Android.Views.MotionEvent e)
    {
        if (!_isActive || _isWizardTransitioning || !_viewModel.IsStatusVisible || _wizardViewModel.IsEndingPreviewVisible
            || e.PointerCount != 1)
        {
            _wizardSwipe.Cancel();
            return;
        }

        var density = (float)DeviceDisplay.Current.MainDisplayInfo.Density;
        var x = e.RawX / density;
        var y = e.RawY / density;
        switch (e.ActionMasked)
        {
            case Android.Views.MotionEventActions.Down:
                if (ContainsTouch(WizardLayout, e.RawX, e.RawY)
                    && !ContainsTouch(VideoPicker, e.RawX, e.RawY)
                    && !ContainsTouch(OrientationPicker, e.RawX, e.RawY)
                    && !ContainsTouch(MessageTitleEntry, e.RawX, e.RawY)
                    && !ContainsTouch(MessageEditor, e.RawX, e.RawY)
                    && !ContainsTouch(PreviewHost, e.RawX, e.RawY))
                {
                    _wizardSwipe.Start(x, y);
                }
                else
                {
                    _wizardSwipe.Cancel();
                }
                break;
            case Android.Views.MotionEventActions.Move:
                _wizardSwipe.Move(x, y);
                break;
            case Android.Views.MotionEventActions.Up:
                var direction = _wizardSwipe.Finish(x, y);
                var command = direction < 0 ? _wizardViewModel.NextStepCommand
                    : direction > 0 ? _wizardViewModel.PreviousStepCommand : null;
                if (command?.CanExecute(null) == true)
                {
                    await AnimateWizardSwipeAsync(direction, command);
                }
                break;
            default:
                _wizardSwipe.Cancel();
                break;
        }
    }

    private async Task AnimateWizardSwipeAsync(int direction, System.Windows.Input.ICommand command)
    {
        var revision = ++_wizardTransitionRevision;
        var step = _wizardViewModel.CurrentStep;
        var distance = direction * Math.Min(WizardContent.Width * 0.2, 100);
        _isWizardTransitioning = true;
        WizardLayout.InputTransparent = true;

        try
        {
            var cancelled = await Task.WhenAll(
                WizardContent.TranslateToAsync(distance, 0, 120, Easing.CubicIn),
                WizardContent.FadeToAsync(0, 120, Easing.CubicIn));
            if (cancelled.Any(value => value) || revision != _wizardTransitionRevision
                || !_isActive || !_viewModel.IsStatusVisible || _wizardViewModel.IsEndingPreviewVisible
                || _wizardViewModel.CurrentStep != step || !command.CanExecute(null))
            {
                return;
            }

            command.Execute(null);
            WizardContent.TranslationX = -distance;
            await Task.WhenAll(
                WizardContent.TranslateToAsync(0, 0, 180, Easing.CubicOut),
                WizardContent.FadeToAsync(1, 180, Easing.CubicOut));
        }
        finally
        {
            if (revision == _wizardTransitionRevision)
            {
                CancelWizardTransition();
            }
        }
    }

    private void CancelWizardTransition()
    {
        _wizardTransitionRevision++;
        WizardContent.CancelAnimations();
        WizardContent.TranslationX = 0;
        WizardContent.Opacity = 1;
        WizardLayout.InputTransparent = false;
        _isWizardTransitioning = false;
    }

    private static bool ContainsTouch(VisualElement element, float x, float y)
    {
        if (!element.IsVisible || element.Handler?.PlatformView is not Android.Views.View view
            || !view.IsShown)
        {
            return false;
        }

        using var bounds = new Android.Graphics.Rect();
        return view.GetGlobalVisibleRect(bounds) && bounds.Contains((int)x, (int)y);
    }

    private static MainActivity GetActivity() =>
        Platform.CurrentActivity as MainActivity
        ?? throw new InvalidOperationException("De Android MainActivity is niet beschikbaar.");
#endif
}
