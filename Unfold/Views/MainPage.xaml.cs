using System.ComponentModel;
using ChristmasBox.Controls;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using CommunityToolkit.Mvvm.Input;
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
    private readonly ExperienceRepository _experienceRepository;
    private readonly IServiceProvider _services;
    private readonly SemaphoreSlim _videoPreparationLock = new(1, 1);
    private readonly SemaphoreSlim _confirmationLock = new(1, 1);
    private MediaElement? _videoPlayer;
    private MediaElement? _previewPlayer;
    private CameraRecordingPreview? _reactionPreview = null;
    private string? _preparedVideoFileName;
    private string? _preparedVideoPath;
    private VideoOption? _lastOrientationVideo;
    private bool _isActive;
    private bool _isMediaOpened;
    private bool _hasStartedForCurrentOpening;
    private bool _previewPlaybackReady;
    private bool _isPreparedExperience;
    private bool _showingDeviceSelection;
    private bool _returnToLibraryOnResume;
    private bool _returningToLibrary;
    private CancellationTokenSource? _readyRequestCancellation;
    private CancellationTokenSource? _confirmationCancellation;
    private CancellationTokenSource? _readyMessageCancellation;
    private CancellationTokenSource? _previewStartCancellation;
    private CancellationTokenSource? _importCancellation;
    private CancellationTokenSource? _endingTransitionCancellation;
    private Task? _initialPageLoad;
    private int _recordingPreflightRevision;
    private bool? _isCompactWizard;
    private VisualElement[] _revealingChoices = [];
#if ANDROID
    private readonly WizardSwipeTracker _wizardSwipe = new();
    private UnboxingVolumeSession? _unboxingVolume;
    private bool _isWizardTransitioning;
    private int _wizardTransitionRevision;
#endif

    public MainPage(
        MainViewModel viewModel,
        ExperienceWizardViewModel wizardViewModel,
        ILogger<MainPage> logger,
        IVideoCatalogService videoCatalogService,
        ExperienceRepository experienceRepository,
        IServiceProvider services)
    {
        Preparation = new PrepareExperienceViewModel();
        InitializeComponent();
        _viewModel = viewModel;
        _wizardViewModel = wizardViewModel;
        _logger = logger;
        _videoCatalogService = videoCatalogService;
        _experienceRepository = experienceRepository;
        _services = services;
        ReactionRecordingEnabled.CheckedChanged += OnReactionRecordingEnabledChanged;
        DeveloperRecordingConsent.CheckedChanged += OnDeveloperConsentChanged;
        DeveloperAudioMode.CheckedChanged += OnDeveloperAudioModeChanged;
        var readyCommand = new AsyncRelayCommand(EnterRecordingReadyModeAsync,
            () => _viewModel.SetReadyForBoxingCommand.CanExecute(null));
        PreparationReadyButton.Command = readyCommand;
        _viewModel.SetReadyForBoxingCommand.CanExecuteChanged +=
            (_, _) => readyCommand.NotifyCanExecuteChanged();
        SummaryPreviewContainer.SizeChanged += OnSummaryPreviewSizeChanged;
        Resources["VideoTemplate"] = new DataTemplate(() =>
        {
            var player = new MediaElement
            {
                AndroidViewType = AndroidViewType.TextureView,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                BackgroundColor = Colors.Black,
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

    public PrepareExperienceViewModel Preparation { get; }

    public void RequestReadyForBoxing()
    {
        if (_isActive || _isPreparedExperience)
        {
            throw new InvalidOperationException("Een verhaal wordt al voorbereid.");
        }
        _readyRequestCancellation = new CancellationTokenSource();
        _isPreparedExperience = true;
        ResetDeveloperRecordingPreflight();
        _returnToLibraryOnResume = false;
        _wizardViewModel.CurrentStep = WizardStep.Summary;
        Preparation.Start();
        PreparationOverlay.IsVisible = true;
    }

    public void CancelReadyRequest()
    {
        ResetDeveloperRecordingPreflight();
        _isPreparedExperience = false;
        _returnToLibraryOnResume = false;
        _readyRequestCancellation?.Cancel();
        _readyRequestCancellation?.Dispose();
        _readyRequestCancellation = null;
        Preparation.Stop();
        PreparationOverlay.IsVisible = false;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        UpdateReactionPreviewLayout(width, height);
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
        PreparationHeader.Spacing = isCompact ? 2 : 5;
        PreparationBrand.FontSize = isCompact ? 20 : 28;
        PreparationTagline.IsVisible = !isCompact;
        PreparationStepTitle.FontSize = isCompact ? 20 : 25;
        PreparationStepDescription.IsVisible = !isCompact;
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
#if ANDROID
        _unboxingVolume = new UnboxingVolumeSession(_viewModel,
            () => GetAudioManager().GetStreamVolume(Android.Media.Stream.Music),
            () => GetAudioManager().GetStreamMaxVolume(Android.Media.Stream.Music),
            volume => GetAudioManager().SetStreamVolume(Android.Media.Stream.Music, volume, default),
            _logger);
#endif
        _lastOrientationVideo = _viewModel.SelectedVideo;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        if (_viewModel.ReactionRecording is { } recording)
        {
            recording.PropertyChanged += OnReactionRecordingPropertyChanged;
        }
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
        if (_isPreparedExperience)
        {
            PreparationOverlay.IsVisible = true;
            _initialPageLoad = PrepareReadyExperienceAsync(_readyRequestCancellation!.Token);
        }
        else if (_initialPageLoad is not { IsCompleted: false })
        {
            _initialPageLoad = InitializePageAsync();
        }
    }

    private async Task PrepareReadyExperienceAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                throw new PlatformNotSupportedException("Video vereist Android 8.0 of hoger.");
            }
            await InitializePageAsync();
            if (cancellationToken.IsCancellationRequested || !_isActive)
            {
                return;
            }
            if (!_viewModel.IsSelectedVideoPrepared)
            {
                var message = _viewModel.StatusText.StartsWith("Video afspelen mislukt:", StringComparison.Ordinal)
                    ? _viewModel.StatusText : _viewModel.ReadyHint;
                throw new InvalidOperationException(message);
            }
            PreparationOverlay.IsVisible = false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ervaring voorbereiden mislukt.");
            if (_isActive && !cancellationToken.IsCancellationRequested)
            {
                await DialogHost.ShowAsync(new UnfoldActionDialog("Voorbereiden mislukt", ex.Message, "OK"));
                await ReturnToExperiencesAsync();
            }
        }
    }

    private async Task ReturnToExperiencesAsync()
    {
        if (_returningToLibrary || !_isActive)
        {
            return;
        }
        _returningToLibrary = true;
        try
        {
            CancelReadyRequest();
            await Shell.Current.GoToAsync("//ExperiencesPage");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Terugkeren naar ervaringen mislukt.");
            if (_isActive)
            {
                await DialogHost.ShowAsync(new UnfoldActionDialog("Terugkeren mislukt", ex.Message, "OK"));
            }
        }
        finally
        {
            _returningToLibrary = false;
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

    private async Task<string?> EnsureVideoPreparedAsync()
    {
        await _videoPreparationLock.WaitAsync();
        try
        {
            var video = _viewModel.SelectedVideo;
            if (video is null)
            {
                return null;
            }
            if (_preparedVideoFileName == video.FileName)
            {
                return _preparedVideoPath;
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
            if (!_isActive || _viewModel.SelectedVideo != video)
            {
                return null;
            }

            _videoPlayer.Source = MediaSource.FromFile(videoPath);
            ApplyPreviewState();
            _preparedVideoFileName = video.FileName;
            _preparedVideoPath = videoPath;
            _viewModel.ReportVideoPrepared(video);
            return videoPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "De geselecteerde video kon niet worden voorbereid.");
            _viewModel.ReportPlaybackFailure(ex.Message);
            return null;
        }
        finally
        {
            _videoPreparationLock.Release();
        }
    }

    protected override void OnDisappearing()
    {
#if ANDROID
        _unboxingVolume?.Dispose();
        _unboxingVolume = null;
#endif
        if (_reactionPreview is not null && _showingDeviceSelection)
        {
            _viewModel.ReactionRecording?.EndPreparation();
        }
        if (!_showingDeviceSelection)
        {
            CancelReadyRequest();
        }
        else
        {
            _recordingPreflightRevision++;
        }
        DialogHost.CancelImmediately();
        CancelChoiceReveal();
        _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
        CancelEndingTransition();
        _viewModel.ResetToWaiting();
        if (!_showingDeviceSelection)
        {
            _viewModel.CancelReadyMode();
        }
        _videoPlayer?.Stop();
        _previewPlayer?.Stop();
        _preparedVideoFileName = null;
        _preparedVideoPath = null;
        _viewModel.CancelVideoOrientationDetection();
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
        if (_viewModel.ReactionRecording is { } recording)
        {
            recording.PropertyChanged -= OnReactionRecordingPropertyChanged;
        }
        _wizardViewModel.PropertyChanged -= OnWizardViewModelPropertyChanged;
        _viewModel.BoxClosed -= OnBoxClosed;
        _confirmationCancellation?.Cancel();
        _readyMessageCancellation?.Cancel();
        _importCancellation?.Cancel();
        Window.Stopped -= OnWindowStopped;
        Window.Resumed -= OnWindowResumed;
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (DialogHost.IsVisible)
        {
            DismissDialog();
            return true;
        }
        if (_isPreparedExperience)
        {
            if (_viewModel.IsReadyForBoxing)
            {
                _viewModel.CancelReadyMode();
            }
            else if (_wizardViewModel.IsEndingPreviewVisible)
            {
                _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
            }
            else if (PreparationOverlay.IsVisible)
            {
                ReturnFromReady();
            }
            else
            {
                ReturnToDeviceSelection();
            }
            return true;
        }
#if ANDROID
        CancelWizardTransition();
        _wizardSwipe.Cancel();
#endif
        if (_wizardViewModel.IsOccasionStep && !_wizardViewModel.IsEndingPreviewVisible)
        {
            OnCancelWizardClicked(this, EventArgs.Empty);
        }
        else
        {
            _wizardViewModel.HandleBack();
        }
        return true;
    }

    private async void DismissDialog() => await DialogHost.DismissAsync();

    private async void ReturnFromReady() => await ReturnToExperiencesAsync();

    private void OnPreparationBackClicked(object? sender, EventArgs e) => ReturnToDeviceSelection();

    private async void ReturnToDeviceSelection() => await ChooseDeviceAsync();

    private async void OnCancelWizardClicked(object? sender, EventArgs e)
    {
        var result = await DialogHost.ShowAsync(new UnfoldConfirmationDialog(
            "Verhaal verlaten?", "Je wijzigingen worden niet bewaard.",
            "Verder bewerken", "Verlaten", isDestructive: true));
        if (result.IsConfirmed)
        {
            await Shell.Current.GoToAsync("//ExperiencesPage");
        }
    }

    private async void OnSaveExperienceClicked(object? sender, EventArgs e)
    {
        if (!_wizardViewModel.CanSave)
        {
            return;
        }
        var saved = _wizardViewModel.CreateDefinition();
        _viewModel.IsBusy = true;
        try
        {
            await _experienceRepository.SaveAsync(saved);
            _wizardViewModel.MarkSaved(saved);
            await Shell.Current.GoToAsync("//ExperiencesPage");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ervaring opslaan mislukt.");
            await DialogHost.ShowAsync(new UnfoldActionDialog("Opslaan mislukt", ex.Message, "OK"));
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentState))
        {
            if (_viewModel.CurrentState == BoxState.Starting)
            {
                _readyMessageCancellation?.Cancel();
                ReadyMessage.IsVisible = false;
            }
            if (_viewModel.CurrentState != BoxState.FadingToEnding)
            {
                CancelEndingTransition();
            }
            ApplyVideoState();
        }

        if (e.PropertyName == nameof(MainViewModel.SelectedVideo))
        {
            var video = _viewModel.SelectedVideo;
            var detectOrientation = video is not null && !_isPreparedExperience
                && (_lastOrientationVideo is null
                    || _lastOrientationVideo.FileName != video.FileName
                    || _lastOrientationVideo.IsImported != video.IsImported);
            if (video is not null)
            {
                _lastOrientationVideo = video;
            }
            _isMediaOpened = false;
            _preparedVideoFileName = null;
            _preparedVideoPath = null;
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
                if (detectOrientation && video is not null)
                {
                    await _viewModel.DetectVideoOrientationAsync(video, EnsureVideoPreparedAsync,
                        ex => _logger.LogError(ex, "Video-oriëntatie herkennen mislukt."));
                }
                else
                {
                    await EnsureVideoPreparedAsync();
                }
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
                _readyMessageCancellation?.Cancel();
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
            if (_viewModel.IsReadyForBoxing)
            {
                _ = ShowReadyMessageAsync();
            }
            else
            {
                _readyMessageCancellation?.Cancel();
            }
            ApplyVideoState();
            if (_viewModel.IsReadyForBoxing)
            {
                await PlayConfirmationAsync();
            }
            else
            {
                _confirmationCancellation?.Cancel();
                if (_isPreparedExperience && _isActive && !_returnToLibraryOnResume)
                {
                    var readyRequest = _readyRequestCancellation;
                    await Task.Yield();
                    if (!ReferenceEquals(readyRequest, _readyRequestCancellation) || _viewModel.IsReadyForBoxing)
                    {
                        return;
                    }
                    if (!_viewModel.IsConnected)
                    {
                        await DialogHost.ShowAsync(new UnfoldActionDialog("Verbinding verloren",
                            "De verbinding met de Unfold Box is verbroken.", "OK"));
                    }
                    else if (_viewModel.StatusText.StartsWith("Video afspelen mislukt:", StringComparison.Ordinal))
                    {
                        await DialogHost.ShowAsync(new UnfoldActionDialog("Video afspelen mislukt",
                            _viewModel.StatusText, "OK"));
                    }
                    if (ReferenceEquals(readyRequest, _readyRequestCancellation) && !_viewModel.IsReadyForBoxing)
                    {
                        await ReturnToExperiencesAsync();
                    }
                }
            }
        }
    }

    private async void OnWizardViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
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
            if (isPreviewVisible)
            {
                _previewPlaybackReady = false;
                _previewPlayer?.Stop();
                if (!OperatingSystem.IsAndroidVersionAtLeast(26))
                {
                    _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
                    await DialogHost.ShowAsync(new UnfoldActionDialog("Voorbeeld niet beschikbaar",
                        "Video vereist Android 8.0 of hoger.", "OK"));
                    return;
                }
                using var cancellation = new CancellationTokenSource();
                _previewStartCancellation = cancellation;
                try
                {
                    var delay = Task.Delay(TimeSpan.FromSeconds(1), cancellation.Token);
                    await EnsureVideoPreparedAsync();
                    await delay;
                    if (!_isActive || !_wizardViewModel.IsEndingPreviewVisible
                        || _previewStartCancellation != cancellation)
                    {
                        return;
                    }
                    if (!_viewModel.IsSelectedVideoPrepared || _videoPlayer?.Source is null)
                    {
                        _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
                        await DialogHost.ShowAsync(new UnfoldActionDialog("Voorbeeld niet beschikbaar",
                            _viewModel.StatusText, "OK"));
                        return;
                    }
                    _previewPlaybackReady = true;
                    ApplyVideoState();
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }
                finally
                {
                    if (_previewStartCancellation == cancellation)
                    {
                        _previewStartCancellation = null;
                    }
                }
            }
            else
            {
                _previewStartCancellation?.Cancel();
                _previewPlaybackReady = false;
                CancelEndingTransition();
                _hasStartedForCurrentOpening = false;
                _videoPlayer?.Stop();
            }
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
        ApplyPlaybackBrightness();

        if (_wizardViewModel.IsEndingPreviewVisible)
        {
            SetPresentationMode(true, true);
            if (_wizardViewModel.IsPreviewVideoVisible && _previewPlaybackReady
                && !_hasStartedForCurrentOpening && _isMediaOpened && _videoPlayer is not null)
            {
                _hasStartedForCurrentOpening = true;
                _videoPlayer.Stop();
                _videoPlayer.Play();
            }
            return;
        }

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
            try
            {
#if ANDROID
                (_unboxingVolume ?? throw new InvalidOperationException("De volumeregeling is niet beschikbaar.")).Begin();
#endif
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Het mediavolume voor de onthulling instellen is mislukt.");
                _viewModel.ReportPlaybackFailure($"Mediavolume instellen mislukt: {ex.Message}");
                return;
            }
            _hasStartedForCurrentOpening = true;
            _videoPlayer.Stop();
            _logger.LogInformation("Video starten vanaf positie {Position}.", _videoPlayer.Position);
            _videoPlayer.Play();
        }
    }

#if ANDROID
    private Android.Media.AudioManager GetAudioManager() =>
        GetActivity().GetSystemService(
            Android.Content.Context.AudioService)
            as Android.Media.AudioManager
            ?? throw new InvalidOperationException(
                "De audio-instellingen zijn niet beschikbaar.");
#endif

    private void ApplyPlaybackBrightness()
    {
#if ANDROID
        if (_isActive)
        {
            GetActivity().SetPlaybackBrightness(!_viewModel.IsReadyForBoxing ? null
                : _viewModel.CurrentState == BoxState.Waiting && !ReadyMessage.IsVisible
                    && _viewModel.ReactionRecording?.IsIndicatorVisible != true ? 0f : 0.8f);
        }

#endif
    }

    private void OnReactionRecordingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReactionRecordingCoordinator.Indicator) && _reactionPreview is not null)
        {
            UpdateReactionPreviewLayout(Width, Height);
        }
        if (e.PropertyName == nameof(ReactionRecordingCoordinator.IsIndicatorVisible))
        {
            try
            {
                ApplyPlaybackBrightness();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Helderheid voor opname-indicator instellen mislukt.");
            }
        }
    }

    private async Task ShowReadyMessageAsync()
    {
        _readyMessageCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _readyMessageCancellation = cancellation;
        ReadyMessage.IsVisible = true;
        ApplyPlaybackBrightness();
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (_readyMessageCancellation == cancellation)
            {
                _readyMessageCancellation = null;
                ReadyMessage.IsVisible = false;
                ApplyPlaybackBrightness();
            }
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
        var isPreview = _wizardViewModel.IsEndingPreviewVisible && _wizardViewModel.IsPreviewVideoVisible;
        var playbackRevision = 0;
        if (!isPreview && !_viewModel.TryBeginEndingTransition(out playbackRevision))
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
                if (isPreview && _wizardViewModel.IsEndingPreviewVisible)
                {
                    _hasStartedForCurrentOpening = false;
                    _wizardViewModel.CompletePreviewVideo();
                    VideoHost.Opacity = 1;
                }
                else if (!isPreview)
                {
                    _viewModel.CompleteEndingTransition(playbackRevision);
                }
            }
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "De overgang naar het eindscherm is mislukt.");
            if (!cancellation.IsCancellationRequested && _isActive)
            {
                if (isPreview)
                {
                    _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
                    await DialogHost.ShowAsync(new UnfoldActionDialog("Voorbeeld mislukt", ex.Message, "OK"));
                }
                else
                {
                    _viewModel.ReportPlaybackFailure($"Overgang naar eindscherm mislukt: {ex.Message}");
                }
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

    private async void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        var isPreview = _wizardViewModel.IsEndingPreviewVisible;
        _isMediaOpened = false;
        _preparedVideoFileName = null;
        _logger.LogError("Video afspelen mislukt: {Error}", e.ErrorMessage);
        _viewModel.ReportPlaybackFailure(e.ErrorMessage);
        if (isPreview && _isActive)
        {
            _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
            await DialogHost.ShowAsync(new UnfoldActionDialog("Voorbeeld mislukt", e.ErrorMessage, "OK"));
        }
    }

    private void OnPreviewMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _logger.LogError("Videopreview mislukt: {Error}", e.ErrorMessage);
        _viewModel.StatusText = $"Videovoorbeeld afspelen mislukt: {e.ErrorMessage}";
    }

    private void OnWindowStopped(object? sender, EventArgs e)
    {
#if ANDROID
        _unboxingVolume?.EndActive();
#endif
        ResetDeveloperRecordingPreflight();
        if (_isPreparedExperience)
        {
            _returnToLibraryOnResume = true;
            _readyRequestCancellation?.Cancel();
        }
        CancelChoiceReveal();
#if ANDROID
        CancelWizardTransition();
#endif
        _wizardViewModel.CloseEndingPreviewCommand.Execute(null);
        CancelEndingTransition();
        _confirmationCancellation?.Cancel();
        _previewPlayer?.Stop();
        _importCancellation?.Cancel();
        _viewModel.ResetToWaiting();
        _viewModel.CancelReadyMode();
    }

    private void ResetDeveloperRecordingPreflight()
    {
        _recordingPreflightRevision++;
        _viewModel.ReactionRecording?.EndPreparation();
        ReactionRecordingEnabled.IsChecked = false;
        DeveloperRecordingConsent.IsChecked = false;
        DeveloperVideoOnlyMode.IsChecked = true;
        DeveloperPreflightStatus.Text = "Bevestig de toestemming en controleer de camera.";
    }

    private void OnReactionRecordingEnabledChanged(object? sender, CheckedChangedEventArgs e)
    {
        ReactionRecordingOptionsPanel.IsVisible = e.Value;
        if (!e.Value)
        {
            DeveloperRecordingConsent.IsChecked = false;
            DeveloperVideoOnlyMode.IsChecked = true;
        }
        InvalidateDeveloperPreflight();
    }

    private void OnDeveloperConsentChanged(object? sender, CheckedChangedEventArgs e)
    {
        _recordingPreflightRevision++;
        _viewModel.ReactionRecording?.EndPreparation();
        if (e.Value && _isPreparedExperience && _isActive)
        {
            _logger.LogInformation("Preparer declared that the recipient verbally consented for this preparation.");
        }
        DeveloperPreflightStatus.Text = e.Value
            ? "Controleer de camera voordat je klaarmaakt."
            : "Opname uit: toestemming en cameracontrole zijn vereist.";
    }

    private void OnDeveloperAudioModeChanged(object? sender, CheckedChangedEventArgs e)
    {
        DeveloperRecordingConsent.IsChecked = false;
        InvalidateDeveloperPreflight();
    }

    private void InvalidateDeveloperPreflight()
    {
        _recordingPreflightRevision++;
        _viewModel.ReactionRecording?.EndPreparation();
        DeveloperPreflightStatus.Text = "Controleer de toestemming en camera opnieuw.";
    }

    private async Task EnterRecordingReadyModeAsync()
    {
        if (!ReactionRecordingEnabled.IsChecked)
        {
            _viewModel.ReactionRecording?.EndPreparation();
            if (_isActive && _isPreparedExperience && _viewModel.SetReadyForBoxingCommand.CanExecute(null))
            {
                _viewModel.SetReadyForBoxingCommand.Execute(null);
            }
            return;
        }
        if (!DeveloperRecordingConsent.IsChecked)
        {
            DeveloperPreflightStatus.Text = "Bevestig de toestemming van de ontvanger of schakel reactie opnemen uit.";
            return;
        }

        var revision = _recordingPreflightRevision;
        var recording = _viewModel.ReactionRecording;
        if (recording is null)
        {
            _logger.LogError("Reaction recording unavailable: coordinator is missing.");
            DeveloperPreflightStatus.Text = "Opnamecontrole niet beschikbaar. Schakel reactie opnemen uit om verder te gaan.";
            return;
        }

        bool approved;
        try
        {
            approved = await recording.VerifyReadyPreflightAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CAMERA-permissie controleren voor de gereedstand mislukt.");
            if (revision == _recordingPreflightRevision && _isActive && _isPreparedExperience)
            {
                _viewModel.ReactionRecording?.EndPreparation();
                DeveloperPreflightStatus.Text = $"Permissie controleren mislukt: {ex.Message}. Schakel reactie opnemen uit om verder te gaan.";
            }
            return;
        }

        if (!approved)
        {
            if (revision == _recordingPreflightRevision && _isActive && _isPreparedExperience)
            {
                _logger.LogWarning("Ready blocked: recording preflight or CAMERA permission is missing.");
                recording.EndPreparation();
                DeveloperPreflightStatus.Text = "Controleer de toestemming en permissies opnieuw of schakel reactie opnemen uit.";
            }
            return;
        }

        if (revision == _recordingPreflightRevision && _isActive && _isPreparedExperience
            && ReactionRecordingEnabled.IsChecked && DeveloperRecordingConsent.IsChecked
            && _viewModel.SetReadyForBoxingCommand.CanExecute(null))
        {
            _viewModel.SetReadyForBoxingCommand.Execute(null);
        }
    }

    private async void OnDeveloperPreflightClicked(object? sender, EventArgs e)
    {
        if (!ReactionRecordingEnabled.IsChecked || !DeveloperRecordingConsent.IsChecked || !_isPreparedExperience || !_isActive)
        {
            DeveloperPreflightStatus.Text = "Bevestig eerst de toestemming van de persoon in beeld.";
            return;
        }
        var revision = ++_recordingPreflightRevision;
        var withAudio = DeveloperAudioMode.IsChecked;
        DeveloperPreflightButton.IsEnabled = false;
        _viewModel.ReactionRecording?.EndPreparation();
        try
        {
            var permission = await Permissions.RequestAsync<Permissions.Camera>();
            if (revision != _recordingPreflightRevision || !_isActive || !_isPreparedExperience
                || _viewModel.IsReadyForBoxing || !ReactionRecordingEnabled.IsChecked || !DeveloperRecordingConsent.IsChecked)
            {
                return;
            }
            if (permission != PermissionStatus.Granted)
            {
                _logger.LogWarning("Reaction recording unavailable: CAMERA permission denied.");
                DeveloperPreflightStatus.Text = "CAMERA-permissie geweigerd. Schakel reactie opnemen uit om zonder opname door te gaan.";
                return;
            }
#if ANDROID
            var available = await Task.Run(() =>
            {
                var context = Android.App.Application.Context;
                var provider = AndroidX.Camera.Lifecycle.ProcessCameraProvider.GetInstance(context).Get()
                    as AndroidX.Camera.Lifecycle.ProcessCameraProvider
                    ?? throw new InvalidOperationException("CameraX-provider niet beschikbaar.");
                return provider.HasCamera(AndroidX.Camera.Core.CameraSelector.DefaultFrontCamera);
            });
#else
            var available = false;
#endif
            if (revision != _recordingPreflightRevision || !_isActive || !_isPreparedExperience
                || _viewModel.IsReadyForBoxing || !ReactionRecordingEnabled.IsChecked || !DeveloperRecordingConsent.IsChecked)
            {
                return;
            }
            if (!available)
            {
                _logger.LogWarning("Reaction recording unavailable: front camera not found.");
                DeveloperPreflightStatus.Text = "Geen frontcamera beschikbaar. Schakel reactie opnemen uit om zonder opname door te gaan.";
                return;
            }
            if (withAudio)
            {
#if ANDROID
                var context = Android.App.Application.Context;
                var microphoneAvailable = context.PackageManager?.HasSystemFeature(Android.Content.PM.PackageManager.FeatureMicrophone) == true;
                if (microphoneAvailable && OperatingSystem.IsAndroidVersionAtLeast(23))
                {
                    microphoneAvailable = context.GetSystemService(Android.Content.Context.AudioService) is Android.Media.AudioManager audioManager
                        && audioManager.GetDevices(Android.Media.GetDevicesTargets.Inputs)?.Length > 0;
                }
#else
                var microphoneAvailable = false;
#endif
                if (!microphoneAvailable)
                {
                    DeveloperPreflightStatus.Text = "Microfoon niet beschikbaar. Kies 'Zonder geluid' of schakel reactie opnemen uit.";
                    return;
                }
                var microphonePermission = await Permissions.RequestAsync<Permissions.Microphone>();
                if (revision != _recordingPreflightRevision || !_isActive || !_isPreparedExperience
                    || _viewModel.IsReadyForBoxing || !ReactionRecordingEnabled.IsChecked
                    || !DeveloperRecordingConsent.IsChecked || !DeveloperAudioMode.IsChecked)
                {
                    return;
                }
                if (microphonePermission != PermissionStatus.Granted)
                {
                    _logger.LogWarning("Reaction audio unavailable: microphone permission denied.");
                    DeveloperPreflightStatus.Text = "Microfoonpermissie geweigerd. Kies 'Zonder geluid' of schakel reactie opnemen uit.";
                    return;
                }
            }
#if ANDROID
            if (Android.App.Application.Context.NoBackupFilesDir?.AbsolutePath is null)
            {
                _logger.LogWarning("Reaction recording unavailable: no-backup storage not found.");
                DeveloperPreflightStatus.Text = "Privéopslag niet beschikbaar. Schakel reactie opnemen uit om zonder opname door te gaan.";
                return;
            }
#endif
            var recording = _viewModel.ReactionRecording
                ?? throw new InvalidOperationException("De opnamecoördinator is niet beschikbaar.");
            var preview = GetReactionPreview();
            recording.ApprovePreflight(DeveloperRecordingConsent.IsChecked, IsRecordingIndicatorVisibleAsync,
                new(withAudio ? ReactionRecordingMode.VideoWithAudio : ReactionRecordingMode.VideoOnly,
                    withAudio && DeveloperRecordingConsent.IsChecked,
                    preview, preview is not null && DeveloperRecordingConsent.IsChecked));
            _logger.LogInformation("Preparer's consent declaration and camera preflight accepted.");
            DeveloperPreflightStatus.Text = "Verklaring bevestigd en camera gecontroleerd; opname staat aan voor deze voorbereiding.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Camera-preflight mislukt.");
            if (revision == _recordingPreflightRevision)
            {
                DeveloperPreflightStatus.Text = $"Camera controleren mislukt: {ex.Message}. Schakel reactie opnemen uit om verder te gaan.";
            }
        }
        finally
        {
            DeveloperPreflightButton.IsEnabled = true;
        }
    }

    private void OnStopReactionRecordingClicked(object? sender, EventArgs e) =>
        _viewModel.ReactionRecording?.StopByUser();

    private CameraRecordingPreview? GetReactionPreview()
    {
#if ANDROID
        if (_reactionPreview is not null)
        {
            return _reactionPreview;
        }
        try
        {
            var preview = new CameraRecordingPreview();
            preview.StateChanged += OnReactionPreviewStateChanged;
            ReactionPreviewFrame.Content = preview;
            _reactionPreview = preview;
            UpdateReactionPreviewLayout(Width, Height);
            return preview;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reaction preview could not be created; recording will continue without preview.");
            return null;
        }
#else
        return null;
#endif
    }

    private void OnReactionPreviewStateChanged(object? sender, EventArgs e)
    {
        UpdateReactionPreviewLayout(Width, Height);
        if (_reactionPreview?.Error is { } error)
        {
            _logger.LogWarning("Reaction preview unavailable: {Error}", error);
        }
    }

    private void UpdateReactionPreviewLayout(double width, double height)
    {
        var previewWidth = Math.Max(1, Math.Min(width * 0.2, Math.Max(1, height - 120) / 0.75));
        ReactionPreviewFrame.WidthRequest = previewWidth;
        ReactionPreviewFrame.HeightRequest = previewWidth * 0.75;
        ReactionPreviewControls.WidthRequest = previewWidth;
        ReactionPreviewControls.HeightRequest = previewWidth * 0.75;
        var visible = _isActive && _reactionPreview?.IsRecordingActive == true;
        ReactionPreviewFrame.Opacity = visible ? 1 : 0;
        ReactionPreviewControls.IsVisible = visible;
    }

    private Task<bool> IsRecordingIndicatorVisibleAsync() => MainThread.InvokeOnMainThreadAsync(() =>
    {
#if ANDROID
        return _isActive && _isPreparedExperience && _viewModel.IsReadyForBoxing
            && RecordingIndicator.IsVisible
            && Platform.CurrentActivity?.Window?.Attributes?.ScreenBrightness > 0
            && RecordingIndicator.Handler?.PlatformView is Android.Views.View { IsShown: true };
#else
        return false;
#endif
    });

    private void OnWindowResumed(object? sender, EventArgs e)
    {
        _viewModel.RefreshConnection();
        if (_returnToLibraryOnResume)
        {
            ReturnFromReady();
        }
    }

    private async Task ChooseDeviceAsync()
    {
        if (!_viewModel.CanSelectVideo)
        {
            return;
        }
        _viewModel.IsBusy = true;
        try
        {
            var selection = _services.GetRequiredService<DeviceSelectionPage>();
            _showingDeviceSelection = _isPreparedExperience;
            if (_isPreparedExperience)
            {
                selection.ShowPreparationProgress();
            }
            await Navigation.PushModalAsync(selection);
            if (await selection.Completion == DeviceSelectionResult.CancelPreparation)
            {
                await ReturnToExperiencesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Apparaatselectie openen mislukt.");
            _viewModel.StatusText = $"Apparaatselectie mislukt: {ex.Message}";
        }
        finally
        {
            _showingDeviceSelection = false;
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
            var prompt = await DialogHost.ShowAsync(new UnfoldPromptDialog(
                "Eigen video", "Hoe wil je deze video noemen?",
                "Video toevoegen", "Annuleren", Path.GetFileNameWithoutExtension(file.FileName)));
            var name = prompt.IsConfirmed ? prompt.Text : null;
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
            _viewModel.StatusText = $"'{video.Name}' is toegevoegd en geselecteerd.";
            _viewModel.SelectedVideo = video;
        }
        catch (OperationCanceledException) when (_importCancellation?.IsCancellationRequested == true)
        {
            _viewModel.StatusText = "Video toevoegen geannuleerd.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Eigen video importeren mislukt.");
            _viewModel.StatusText = $"Video toevoegen is niet gelukt: {ex.Message}";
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
            var prompt = await DialogHost.ShowAsync(new UnfoldPromptDialog(
                "Video hernoemen", "Nieuwe naam voor je video", "Opslaan", "Annuleren", video.Name));
            var name = prompt.IsConfirmed ? prompt.Text : null;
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
            var experiences = await _experienceRepository.LoadAsync();
            if (experiences.Any(item => item.VideoId == ExperienceWizardViewModel.GetVideoId(video)))
            {
                await DialogHost.ShowAsync(new UnfoldActionDialog("Video in gebruik",
                    "Deze video wordt gebruikt in een opgeslagen verhaal. Kies eerst een andere video voor dat verhaal of verwijder het verhaal.",
                    "OK"));
                return;
            }
            var confirmation = await DialogHost.ShowAsync(new UnfoldConfirmationDialog("Eigen video verwijderen",
                $"'{video.Name}' uit de app verwijderen? Het oorspronkelijke bestand blijft behouden.",
                "Annuleren", "Verwijderen", isDestructive: true));
            if (!confirmation.IsConfirmed)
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
        await PlayConfirmationAsync(boxClosed: true);
    }

    private async Task PlayConfirmationAsync(bool boxClosed = false)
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
                if (boxClosed)
                {
                    await SuccessSound.PlayAsync(cancellation.Token);
                }
                else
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
            _logger.LogError(ex, "Het bevestigingssignaal afspelen mislukt.");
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
            || DialogHost.IsVisible || PreparationOverlay.IsVisible || _isPreparedExperience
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
                    && !ContainsTouch(ExperienceNameEntry, e.RawX, e.RawY)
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
