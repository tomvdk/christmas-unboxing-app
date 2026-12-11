using ChristmasBox.Models;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChristmasBox.ViewModels;

/// <summary>
/// Beheert de verbindingsstatus en de videomodus, zonder een UI-control te kennen.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IBluetoothService _bluetoothService;

    [ObservableProperty]
    private BoxState _currentState = BoxState.Waiting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    private bool _isVideoVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionStatus))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private bool _isBusy;

    /// <summary>De grote berichtentekst in het midden van het scherm.</summary>
    [ObservableProperty]
    private string _statusText = "Waiting for Christmas...";

    public MainViewModel(IBluetoothService bluetoothService)
    {
        _bluetoothService = bluetoothService;

        // Reageren op events uit de BLE-laag.
        _bluetoothService.BoxEventReceived += OnBoxEventReceived;
        _bluetoothService.ConnectionStateChanged += OnConnectionStateChanged;
    }

    /// <summary>Leesbare verbindingsstatus voor de UI.</summary>
    public string ConnectionStatus => IsConnected ? "Verbonden" : "Niet verbonden";

    public bool IsStatusVisible => !IsVideoVisible;

    partial void OnCurrentStateChanged(BoxState value)
    {
        IsVideoVisible = value == BoxState.Playing;
    }

    public void ResetToWaiting()
    {
        CurrentState = BoxState.Waiting;
        StatusText = "Waiting for Christmas...";
    }

    public void ReportPlaybackFailure(string message)
    {
        ResetToWaiting();
        StatusText = $"Video afspelen mislukt: {message}";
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
            if (CurrentState == BoxState.Waiting)
            {
                StatusText = connected
                    ? "Waiting for Christmas..."
                    : "ChristmasBox niet gevonden 😢";
            }
        }
        finally
        {
            IsBusy = false;
        }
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
                    if (DeviceInfo.Version.Major < 8)
                    {
                        StatusText = "Video vereist Android 8.0 of hoger.";
                        break;
                    }

                    if (CurrentState != BoxState.Playing)
                    {
                        StatusText = string.Empty;
                        CurrentState = BoxState.Playing;
                    }
                    break;
                case BoxEventType.BoxClosed:
                    ResetToWaiting();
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

    private void OnConnectionStateChanged(object? sender, bool connected)
    {
        MainThread.BeginInvokeOnMainThread(() => IsConnected = connected);
    }
}
