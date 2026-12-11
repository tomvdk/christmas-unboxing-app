using ChristmasBox.Models;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChristmasBox.ViewModels;

/// <summary>
/// ViewModel voor het hoofdscherm: toont de verbindingsstatus en het
/// grote berichtencentrum, en reageert op BLE-events van de BluetoothService.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IBluetoothService _bluetoothService;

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
            StatusText = connected
                ? "Waiting for Christmas..."
                : "ChristmasBox niet gevonden 😢";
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
    /// Centrale plek om BLE-events af te handelen.
    /// Nieuwe triggers (video, muziek, foto's, ...) voeg je hier toe.
    /// </summary>
    private void OnBoxEventReceived(object? sender, BoxEventReceivedEventArgs e)
    {
        // BLE-callbacks komen op een achtergrondthread binnen;
        // UI-updates moeten op de main thread gebeuren.
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StatusText = e.EventType switch
            {
                BoxEventType.MerryChristmas => "🎄 MERRY CHRISTMAS 🎄",
                BoxEventType.PlayVideo => "🎬 Play Video (coming soon)",
                BoxEventType.PlayMusic => "🎵 Play Music (coming soon)",
                BoxEventType.ShowPhotos => "🖼️ Show Photos (coming soon)",
                _ => $"Onbekend event ({e.RawValue})",
            };
        });
    }

    private void OnConnectionStateChanged(object? sender, bool connected)
    {
        MainThread.BeginInvokeOnMainThread(() => IsConnected = connected);
    }
}
