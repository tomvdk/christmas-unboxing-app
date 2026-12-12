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
    private CancellationTokenSource? _videoStartCancellation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(CanSelectVideo))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private BoxState _currentState = BoxState.Waiting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsReadyScreenVisible))]
    private bool _isVideoVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    [NotifyPropertyChangedFor(nameof(IsReadyScreenVisible))]
    [NotifyPropertyChangedFor(nameof(CanSelectVideo))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isReadyForBoxing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionStatus))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private VideoOption? _selectedVideo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetReadyForBoxingCommand))]
    private bool _isSelectedVideoPrepared;

    [ObservableProperty]
    private PlaybackOrientation _selectedPlaybackOrientation = PlaybackOrientation.Portrait;

    /// <summary>De grote berichtentekst in het midden van het scherm.</summary>
    [ObservableProperty]
    private string _statusText = "Waiting for Christmas...";

    public MainViewModel(IBluetoothService bluetoothService, IVideoCatalogService videoCatalogService)
    {
        _bluetoothService = bluetoothService;
        _videoCatalogService = videoCatalogService;

        // Reageren op events uit de BLE-laag.
        _bluetoothService.BoxEventReceived += OnBoxEventReceived;
        _bluetoothService.ConnectionStateChanged += OnConnectionStateChanged;
    }

    /// <summary>Leesbare verbindingsstatus voor de UI.</summary>
    public string ConnectionStatus => IsConnected ? "Verbonden" : "Niet verbonden";

    public ObservableCollection<VideoOption> Videos { get; } = new();

    public IReadOnlyList<PlaybackOrientation> PlaybackOrientations { get; } =
        Enum.GetValues<PlaybackOrientation>();

    public event EventHandler? BoxClosed;

    public bool IsStatusVisible => !IsVideoVisible && !IsReadyForBoxing;

    public bool IsReadyScreenVisible => IsReadyForBoxing && !IsVideoVisible;

    public bool CanSelectVideo => !IsReadyForBoxing && CurrentState != BoxState.Playing;

    public async Task LoadVideosAsync()
    {
        if (Videos.Count > 0)
        {
            return;
        }

        try
        {
            var videos = await _videoCatalogService.LoadAsync();
            foreach (var video in videos)
            {
                Videos.Add(video);
            }

            StatusText = "Selecteer een video en maak verbinding met ChristmasBox.";
        }
        catch (Exception ex)
        {
            StatusText = $"Video's laden mislukt: {ex.Message}";
        }
    }

    public void ResetToWaiting()
    {
        _videoStartCancellation?.Cancel();
        CurrentState = BoxState.Waiting;
        StatusText = IsReadyForBoxing ? string.Empty : "Waiting for Christmas...";
    }

    public void SetVideoPrepared(bool isPrepared)
    {
        IsSelectedVideoPrepared = isPrepared;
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
    }

    public void CancelReadyMode()
    {
        ResetToWaiting();
        IsReadyForBoxing = false;
        StatusText = IsConnected ? "Waiting for Christmas..." : "Niet verbonden met ChristmasBox.";
    }

    private bool CanConnect() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        IsBusy = true;
        try
        {
            // Android 12+ vereist runtime-permissies voor BLE-scan/connect.
            if (!await RequestBluetoothPermissionsAsync())
            {
                StatusText = "Bluetooth-permissies geweigerd";
                return;
            }

            StatusText = "Searching for ChristmasBox...";
            var connected = await _bluetoothService.ConnectAsync();
            if (!IsReadyForBoxing && CurrentState == BoxState.Waiting)
            {
                StatusText = connected
                    ? Videos.Count > 0 ? "Kies een video en tik op Ready for boxing." : "Waiting for Christmas..."
                    : "ChristmasBox niet gevonden 😢";
            }
        }
        finally
        {
            IsBusy = false;
        }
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
        IsReadyForBoxing = true;
        StatusText = string.Empty;
    }

    [RelayCommand]
    private void CancelReady() => CancelReadyMode();

    partial void OnCurrentStateChanged(BoxState value)
    {
        IsVideoVisible = value == BoxState.Playing;
    }

    partial void OnSelectedVideoChanged(VideoOption? value)
    {
        IsSelectedVideoPrepared = false;
    }

    private static async Task<bool> RequestBluetoothPermissionsAsync()
    {
        // Dekt BLUETOOTH_SCAN / BLUETOOTH_CONNECT op Android 12+ (API 31+).
        var bluetoothStatus = await Permissions.RequestAsync<Permissions.Bluetooth>();
        if (bluetoothStatus != PermissionStatus.Granted)
        {
            return false;
        }

        // Op Android 11 en lager is locatie vereist om BLE te scannen.
        if (DeviceInfo.Platform == DevicePlatform.Android && !OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            var locationStatus = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            return locationStatus == PermissionStatus.Granted;
        }

        return true;
    }

    /// <summary>
    /// BLE-callbacks wijzigen de toestand uitsluitend op de main thread.
    /// </summary>
    private void OnBoxEventReceived(object? sender, BoxEventReceivedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            switch (e.EventType)
            {
                case BoxEventType.BoxOpened:
                    if (!IsReadyForBoxing || SelectedVideo is null)
                    {
                        StatusText = "Selecteer een video en tik op Ready for boxing.";
                        break;
                    }

                    if (DeviceInfo.Version.Major < 8)
                    {
                        IsReadyForBoxing = false;
                        StatusText = "Video vereist Android 8.0 of hoger.";
                        break;
                    }

                    if (CurrentState == BoxState.Waiting)
                    {
                        StatusText = string.Empty;
                        CurrentState = BoxState.Starting;
                        _ = StartVideoAfterDelayAsync();
                    }
                    break;
                case BoxEventType.BoxClosed:
                    ResetToWaiting();
                    BoxClosed?.Invoke(this, EventArgs.Empty);
                    break;
                default:
                    if (CurrentState == BoxState.Waiting)
                    {
                        StatusText = $"Onbekend event ({e.RawValue})";
                    }
                    break;
            }
        });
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
            if (!connected && IsReadyForBoxing)
            {
                CancelReadyMode();
                StatusText = "Bluetoothverbinding verloren. Verbind opnieuw.";
            }
        });
    }
}
