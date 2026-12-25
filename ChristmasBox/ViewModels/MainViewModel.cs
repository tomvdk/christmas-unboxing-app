using ChristmasBox.Models;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace ChristmasBox.ViewModels;

/// <summary>
/// Beheert de verbindingsstatus en de videomodus, zonder een UI-control te kennen.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IBluetoothService _bluetoothService;
    private readonly IVideoCatalogService _videoCatalogService;
    private readonly ThemeManager _themeManager;
    private readonly Func<bool> _supportsVideo;
    private bool _updatingThemeSelection;
    private CancellationTokenSource? _videoStartCancellation;
    private int _playbackRevision;
    private int _orientationDetectionRevision;
    private int _orientationSelectionRevision;

    [ObservableProperty]
    private ThemeCategory _selectedThemeCategory;

    [ObservableProperty]
    private ThemeVariant _selectedThemeVariant;

    [ObservableProperty]
    private IThemeDefinition _selectedTheme;

    [ObservableProperty]
    private IReadOnlyList<ThemeVariant> _themeVariants = Array.Empty<ThemeVariant>();

    [ObservableProperty]
    private string _endingTitle;

    [ObservableProperty]
    private string _endingMessage;

    [ObservableProperty]
    private ExperienceDefinition? _currentExperience;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsEndingVisible))]
    [NotifyPropertyChangedFor(nameof(IsReadyScreenVisible))]
    [NotifyPropertyChangedFor(nameof(CanSelectVideo))]
    [NotifyPropertyChangedFor(nameof(CanManageOwnVideo))]
    [NotifyPropertyChangedFor(nameof(ReadyHint))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private BoxState _currentState = BoxState.Waiting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsReadyScreenVisible))]
    private bool _isVideoVisible;

    [ObservableProperty]
    private bool _isVideoCloseVisible;

    [ObservableProperty]
    private bool _isEndingCloseVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsReadyScreenVisible))]
    [NotifyPropertyChangedFor(nameof(IsEndingVisible))]
    [NotifyPropertyChangedFor(nameof(CanSelectVideo))]
    [NotifyPropertyChangedFor(nameof(CanManageOwnVideo))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isReadyForBoxing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionStatus))]
    [NotifyPropertyChangedFor(nameof(DeviceButtonText))]
    [NotifyPropertyChangedFor(nameof(ReadyHint))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelectVideo))]
    [NotifyPropertyChangedFor(nameof(CanManageOwnVideo))]
    [NotifyPropertyChangedFor(nameof(ReadyHint))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManageOwnVideo))]
    [NotifyPropertyChangedFor(nameof(ReadyHint))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private VideoOption? _selectedVideo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadyHint))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isSelectedVideoPrepared;

    [ObservableProperty]
    private PlaybackOrientation _selectedPlaybackOrientation = PlaybackOrientation.Portrait;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManageOwnVideo))]
    private bool _isDetectingVideoOrientation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionStatus))]
    private BleDeviceOption? _connectedDevice;

    [ObservableProperty]
    private bool _isImporting;

    [ObservableProperty]
    private double _importProgress;

    [ObservableProperty]
    private string _importStatus = string.Empty;

    /// <summary>De grote berichtentekst in het midden van het scherm.</summary>
    [ObservableProperty]
    private string _statusText = "Every gift has a story.";

    public MainViewModel(IBluetoothService bluetoothService, IVideoCatalogService videoCatalogService,
        ThemeManager themeManager, ReactionRecordingCoordinator? reactionRecording = null,
        Func<bool>? supportsVideo = null)
    {
        _bluetoothService = bluetoothService;
        _videoCatalogService = videoCatalogService;
        _themeManager = themeManager;
        ReactionRecording = reactionRecording;
        _supportsVideo = supportsVideo ?? (() => DeviceInfo.Version.Major >= 8);
        _selectedTheme = themeManager.CurrentTheme;
        _selectedThemeCategory = _selectedTheme.Category;
        _selectedThemeVariant = _selectedTheme.Variant;
        _themeVariants = themeManager.GetVariants(_selectedThemeCategory);
        var endingDefaults = themeManager.GetEndingDefaults();
        _endingTitle = endingDefaults.Title;
        _endingMessage = endingDefaults.Message;

        // Reageren op events uit de BLE-laag.
        _bluetoothService.BoxEventReceived += OnBoxEventReceived;
        _bluetoothService.ConnectionStateChanged += OnConnectionStateChanged;
    }

    /// <summary>Leesbare verbindingsstatus voor de UI.</summary>
    public string ConnectionStatus => IsConnected && ConnectedDevice is { } device
        ? $"Verbonden met {device.DisplayName} ({device.ShortId})" : "Niet verbonden";

    public string DeviceButtonText => IsConnected ? "Andere Unfold Box kiezen" : "Kies een Unfold Box";

    public string ReadyHint => IsBusy ? "Even wachten tot de huidige actie klaar is."
        : !IsConnected ? "Verbind eerst je Unfold Box."
        : SelectedVideo is null ? "Kies een cadeauvideo."
        : !IsSelectedVideoPrepared ? "De geselecteerde video wordt voorbereid."
        : "";

    public ObservableCollection<VideoOption> Videos { get; } = new();

    public IReadOnlyList<ThemeCategory> ThemeCategories => _themeManager.Categories;

    public IReadOnlyList<PlaybackOrientation> PlaybackOrientations { get; } =
        Enum.GetValues<PlaybackOrientation>();

    public event EventHandler? BoxClosed;
    public ReactionRecordingCoordinator? ReactionRecording { get; }

    public bool IsStatusVisible => !IsVideoVisible && !IsReadyForBoxing && !IsEndingVisible;

    public bool IsReadyScreenVisible => IsReadyForBoxing && !IsVideoVisible && !IsEndingVisible;

    public bool IsEndingVisible => IsReadyForBoxing
        && (CurrentState is BoxState.FadingToEnding or BoxState.ShowingEnding);

    public bool CanSelectVideo => !IsBusy && !IsReadyForBoxing && CurrentState == BoxState.Waiting;

    public bool CanManageOwnVideo => CanSelectVideo && !IsDetectingVideoOrientation && SelectedVideo?.IsImported == true;

    internal static int GetUnboxingVolume(int currentVolume, int maximumVolume)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumVolume);
        ArgumentOutOfRangeException.ThrowIfNegative(currentVolume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(currentVolume, maximumVolume);
        return Math.Max(currentVolume, maximumVolume / 2 + maximumVolume % 2);
    }

    public async Task LoadVideosAsync(bool reload = false)
    {
        if (!reload && Videos.Count > 0)
        {
            return;
        }

        try
        {
            var videos = await _videoCatalogService.LoadAsync();
            var selected = SelectedVideo;
            Videos.Clear();
            foreach (var video in videos)
            {
                Videos.Add(video);
            }
            SelectedVideo = selected is null ? null
                : videos.FirstOrDefault(video => video.FileName == selected.FileName && video.IsImported == selected.IsImported);
            StatusText = "Kies een video voor je verhaal.";
        }
        catch (Exception ex)
        {
            StatusText = $"Video's laden mislukt: {ex.Message}";
        }
    }

    public void ResetToWaiting()
    {
        _playbackRevision++;
        _videoStartCancellation?.Cancel();
        IsEndingCloseVisible = false;
        CurrentState = BoxState.Waiting;
        StatusText = IsReadyForBoxing ? string.Empty : "Every gift has a story.";
    }

    public void SetVideoPrepared(bool isPrepared)
    {
        IsSelectedVideoPrepared = isPrepared;
    }

    public async Task DetectVideoOrientationAsync(VideoOption video, Func<Task<string?>> prepareVideo,
        Action<Exception> logError)
    {
        var request = ++_orientationDetectionRevision;
        var selectionRevision = _orientationSelectionRevision;
        IsDetectingVideoOrientation = true;
        try
        {
            var path = await prepareVideo();
            if (path is null || request != _orientationDetectionRevision || SelectedVideo != video)
            {
                return;
            }
            var orientation = await _videoCatalogService.GetOrientationAsync(path);
            if (request != _orientationDetectionRevision || SelectedVideo != video
                || selectionRevision != _orientationSelectionRevision)
            {
                return;
            }
            if (orientation is { } detected)
            {
                SelectedPlaybackOrientation = detected;
            }
            else
            {
                StatusText = "De video is vierkant. Kies zelf een schermrichting.";
            }
        }
        catch (Exception ex)
        {
            logError(ex);
            if (request == _orientationDetectionRevision && SelectedVideo == video)
            {
                StatusText = $"Schermrichting herkennen mislukt: {ex.Message} Kies zelf een schermrichting.";
            }
        }
        finally
        {
            if (request == _orientationDetectionRevision)
            {
                IsDetectingVideoOrientation = false;
            }
        }
    }

    public void CancelVideoOrientationDetection()
    {
        _orientationDetectionRevision++;
        IsDetectingVideoOrientation = false;
    }

    public void ReportVideoPrepared(VideoOption video)
    {
        if (SelectedVideo == video)
        {
            IsSelectedVideoPrepared = true;
        }
    }

    public void ReportPlaybackFailure(string message)
    {
        ResetToWaiting();
        IsReadyForBoxing = false;
        IsSelectedVideoPrepared = false;
        StatusText = $"Video afspelen mislukt: {message}";
        ReactionRecording?.EndPreparation();
    }

    public void CancelReadyMode()
    {
        ResetToWaiting();
        IsReadyForBoxing = false;
        CurrentExperience = null;
        StatusText = IsConnected ? "Every gift has a story." : "Niet verbonden met een Unfold Box.";
        ReactionRecording?.EndPreparation();
    }

    public void RefreshConnection()
    {
        ConnectedDevice = _bluetoothService.ConnectedDevice;
        IsConnected = _bluetoothService.IsConnected;
        if (!IsConnected && IsReadyForBoxing)
        {
            CancelReadyMode();
        }
    }

    public void SelectTheme(ThemeCategory category, ThemeVariant variant)
    {
        var themeVariants = _themeManager.GetVariants(category);
        if (!themeVariants.Contains(variant))
        {
            throw new ArgumentException($"Theme {category}.{variant} is not registered.", nameof(variant));
        }

        _updatingThemeSelection = true;
        try
        {
            SelectedThemeCategory = category;
            ThemeVariants = themeVariants;
            SelectedThemeVariant = variant;
        }
        finally
        {
            _updatingThemeSelection = false;
        }

        ApplySelectedTheme();
    }

    private bool CanSetReadyForBoxing() =>
        IsConnected
        && SelectedVideo is not null
        && IsSelectedVideoPrepared
        && !IsBusy
        && CurrentState == BoxState.Waiting
        && !IsReadyForBoxing;

    [RelayCommand(CanExecute = nameof(CanSetReadyForBoxing))]
    private void SetReadyForBoxing()
    {
        var video = SelectedVideo ?? throw new InvalidOperationException("Selecteer eerst een cadeauvideo.");
        CurrentExperience = _themeManager.CreateExperience(video.Name, EndingTitle, EndingMessage);
        IsReadyForBoxing = true;
        StatusText = string.Empty;
    }

    [RelayCommand]
    private void CancelReady() => CancelReadyMode();

    [RelayCommand]
    private void ShowVideoClose()
    {
        if (IsVideoVisible)
        {
            IsVideoCloseVisible = true;
        }
    }

    [RelayCommand]
    private void ShowEndingClose()
    {
        if (CurrentState == BoxState.ShowingEnding && IsEndingVisible)
        {
            IsEndingCloseVisible = true;
        }
    }

    partial void OnCurrentStateChanged(BoxState value)
    {
        if (value != BoxState.FadingToEnding)
        {
            IsVideoCloseVisible = false;
        }
        if (value != BoxState.ShowingEnding)
        {
            IsEndingCloseVisible = false;
        }
        IsVideoVisible = value is BoxState.Playing or BoxState.FadingToEnding;
    }

    public bool TryBeginEndingTransition(out int playbackRevision)
    {
        playbackRevision = _playbackRevision;
        if (!IsReadyForBoxing || CurrentState != BoxState.Playing || CurrentExperience is null)
        {
            return false;
        }
        IsEndingCloseVisible = false;
        CurrentState = BoxState.FadingToEnding;
        return true;
    }

    public bool CompleteEndingTransition(int playbackRevision)
    {
        if (playbackRevision != _playbackRevision || !IsReadyForBoxing
            || CurrentState != BoxState.FadingToEnding)
        {
            return false;
        }
        CurrentState = BoxState.ShowingEnding;
        return true;
    }

    partial void OnSelectedVideoChanged(VideoOption? value)
    {
        CancelVideoOrientationDetection();
        IsSelectedVideoPrepared = false;
    }

    partial void OnSelectedPlaybackOrientationChanged(PlaybackOrientation value) =>
        _orientationSelectionRevision++;

    partial void OnSelectedThemeCategoryChanged(ThemeCategory value)
    {
        if (_updatingThemeSelection)
        {
            return;
        }

        var variants = _themeManager.GetVariants(value);
        _updatingThemeSelection = true;
        ThemeVariants = variants;
        SelectedThemeVariant = variants.Contains(SelectedThemeVariant) ? SelectedThemeVariant : variants[0];
        _updatingThemeSelection = false;
        ApplySelectedTheme();
    }

    partial void OnSelectedThemeVariantChanged(ThemeVariant value)
    {
        if (_updatingThemeSelection)
        {
            return;
        }
        if (!ThemeVariants.Contains(value))
        {
            // Android can clear SelectedItem while a picker's ItemsSource is replaced.
            _updatingThemeSelection = true;
            SelectedThemeVariant = SelectedTheme.Variant;
            _updatingThemeSelection = false;
            return;
        }
        ApplySelectedTheme();
    }

    private void ApplySelectedTheme()
    {
        var previousDefaults = _themeManager.GetEndingDefaults();
        _themeManager.SetTheme(SelectedThemeCategory, SelectedThemeVariant);
        SelectedTheme = _themeManager.CurrentTheme;
        var defaults = _themeManager.GetEndingDefaults();
        if (EndingTitle == previousDefaults.Title || string.IsNullOrWhiteSpace(EndingTitle))
        {
            EndingTitle = defaults.Title;
        }
        if (EndingMessage == previousDefaults.Message || string.IsNullOrWhiteSpace(EndingMessage))
        {
            EndingMessage = defaults.Message;
        }
    }

    /// <summary>
    /// BLE-callbacks wijzigen de toestand uitsluitend op de main thread.
    /// </summary>
    private void OnBoxEventReceived(object? sender, BoxEventReceivedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() => HandleBoxEvent(e));
    }

    internal void HandleBoxEvent(BoxEventReceivedEventArgs e)
    {
        switch (e.EventType)
        {
            case BoxEventType.BoxOpened:
                if (!IsReadyForBoxing || SelectedVideo is null)
                {
                    StatusText = "Selecteer een video en tik op Klaarzetten.";
                    break;
                }

                if (CurrentState != BoxState.Waiting)
                {
                    break;
                }

                if (!_supportsVideo())
                {
                    IsReadyForBoxing = false;
                    StatusText = "Video vereist Android 8.0 of hoger.";
                    ReactionRecording?.EndPreparation();
                    break;
                }

                StatusText = string.Empty;
                CurrentState = BoxState.Starting;
                _ = StartVideoAfterDelayAsync();
                ReactionRecording?.AcceptedOpen();
                break;
            case BoxEventType.BoxClosed:
                ResetToWaiting();
                ReactionRecording?.AcceptedClose();
                BoxClosed?.Invoke(this, EventArgs.Empty);
                break;
            default:
                if (CurrentState == BoxState.Waiting)
                {
                    StatusText = $"Onbekende gebeurtenis ({e.RawValue})";
                }
                break;
        }
    }

    private async Task StartVideoAfterDelayAsync()
    {
        using var cancellation = new CancellationTokenSource();
        _videoStartCancellation = cancellation;
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellation.Token);
            if (!cancellation.IsCancellationRequested
                && IsReadyForBoxing
                && CurrentState == BoxState.Starting)
            {
                CurrentState = BoxState.Playing;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // CLOSE of verlaten van de gereedstand annuleert de geplande start.
        }
        finally
        {
            if (_videoStartCancellation == cancellation)
            {
                _videoStartCancellation = null;
            }
        }
    }

    private void OnConnectionStateChanged(object? sender, bool connected)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsConnected = connected;
            ConnectedDevice = _bluetoothService.ConnectedDevice;
            if (!connected && IsReadyForBoxing)
            {
                CancelReadyMode();
                StatusText = "Bluetoothverbinding verloren. Verbind opnieuw.";
            }
        });
    }
}
