using System.Collections.ObjectModel;
using ChristmasBox.Models;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.ViewModels;

public partial class DeviceSelectionViewModel : ObservableObject
{
    private readonly IBluetoothService _bluetoothService;
    private readonly ILogger<DeviceSelectionViewModel> _logger;
    private CancellationTokenSource? _scanCancellation;
    private CancellationTokenSource? _connectCancellation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelectDevice))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopScanCommand))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelectDevice))]
    [NotifyPropertyChangedFor(nameof(CanContinue))]
    [NotifyPropertyChangedFor(nameof(IsDeviceBusy))]
    [NotifyPropertyChangedFor(nameof(ShowChangeDevice))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    private bool _isConnecting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelectDevice))]
    [NotifyPropertyChangedFor(nameof(CanContinue))]
    [NotifyPropertyChangedFor(nameof(CanCancelPreparation))]
    [NotifyPropertyChangedFor(nameof(IsDeviceBusy))]
    [NotifyPropertyChangedFor(nameof(ShowChangeDevice))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    private bool _isDisconnecting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSelectionControls))]
    [NotifyPropertyChangedFor(nameof(ShowConnectedDevice))]
    [NotifyPropertyChangedFor(nameof(ShowChangeDevice))]
    [NotifyPropertyChangedFor(nameof(ShowCancelDeviceSelection))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    private bool _isPreparing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanContinue))]
    [NotifyPropertyChangedFor(nameof(ShowSelectionControls))]
    [NotifyPropertyChangedFor(nameof(ShowConnectedDevice))]
    [NotifyPropertyChangedFor(nameof(ShowChangeDevice))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanContinue))]
    [NotifyPropertyChangedFor(nameof(ShowSelectionControls))]
    [NotifyPropertyChangedFor(nameof(ShowConnectedDevice))]
    [NotifyPropertyChangedFor(nameof(ShowChangeDevice))]
    [NotifyPropertyChangedFor(nameof(ShowCancelDeviceSelection))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    private bool _isChangingDevice;

    [ObservableProperty]
    private BleDeviceOption? _connectedDevice;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private BleDeviceOption? _selectedDevice;

    [ObservableProperty]
    private string _statusText = "Zoek je Unfold Box in de buurt.";

    [ObservableProperty]
    private bool _needsPermissionSettings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDisconnectError))]
    private string _disconnectError = string.Empty;

    public DeviceSelectionViewModel(IBluetoothService bluetoothService, ILogger<DeviceSelectionViewModel> logger)
    {
        _bluetoothService = bluetoothService;
        _logger = logger;
    }

    public ObservableCollection<BleDeviceOption> Devices { get; } = new();
    public bool CanSelectDevice => !IsConnecting && !IsDisconnecting;
    public bool CanContinue => IsConnected && !IsConnecting && !IsDisconnecting && !IsChangingDevice;
    public bool CanCancelPreparation => !IsDisconnecting;
    public bool IsDeviceBusy => IsConnecting || IsDisconnecting;
    public bool HasDisconnectError => !string.IsNullOrEmpty(DisconnectError);
    public bool ShowSelectionControls => !IsPreparing || !IsConnected || IsChangingDevice;
    public bool ShowConnectedDevice => IsPreparing && IsConnected && !IsChangingDevice;
    public bool ShowCancelDeviceSelection => !IsPreparing || IsChangingDevice;
    public bool ShowChangeDevice => IsPreparing && IsConnected && !IsConnecting
        && !IsDisconnecting && !IsChangingDevice;
    public event EventHandler? Connected;

    public void RefreshConnection()
    {
        ConnectedDevice = _bluetoothService.ConnectedDevice;
        IsConnected = _bluetoothService.IsConnected;
        if (!IsConnected)
        {
            IsChangingDevice = false;
        }
    }

    public void BeginDeviceChange()
    {
        DisconnectError = string.Empty;
        IsChangingDevice = true;
    }

    public void CancelDeviceChange()
    {
        _scanCancellation?.Cancel();
        _connectCancellation?.Cancel();
        SelectedDevice = null;
        IsChangingDevice = false;
    }

    partial void OnSelectedDeviceChanged(BleDeviceOption? value)
    {
        if (value is not null)
        {
            _scanCancellation?.Cancel();
        }
    }

    private bool CanScan() => !IsScanning && !IsConnecting && !IsDisconnecting;
    private bool CanConnect() => SelectedDevice is not null && !IsConnecting && !IsDisconnecting;
    private bool CanStopScan() => IsScanning;
    private bool CanDisconnect() => IsPreparing && IsConnected && !IsConnecting
        && !IsDisconnecting && !IsChangingDevice;

    [RelayCommand(CanExecute = nameof(CanStopScan))]
    private void StopScan() => _scanCancellation?.Cancel();

    [RelayCommand]
    private async Task SelectDeviceAsync(BleDeviceOption device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!CanSelectDevice)
        {
            return;
        }
        SelectedDevice = device;
        await ConnectCommand.ExecuteAsync(null);
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _scanCancellation = cancellation;
        IsScanning = true;
        NeedsPermissionSettings = false;
        Devices.Clear();
        SelectedDevice = null;
        void OnDiscovered(object? sender, BleDeviceOption device)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (cancellation.IsCancellationRequested || _scanCancellation != cancellation)
                {
                    return;
                }
                var existing = Devices.FirstOrDefault(item => item.Id == device.Id);
                if (existing is not null && existing != device)
                {
                    var index = Devices.IndexOf(existing);
                    var selected = SelectedDevice?.Id == device.Id;
                    Devices[index] = device;
                    if (selected)
                    {
                        SelectedDevice = device;
                    }
                }
                else if (existing is null)
                {
                    Devices.Add(device);
                }
            });
        }
        try
        {
            if (!await RequestBluetoothPermissionsAsync())
            {
                NeedsPermissionSettings = true;
                StatusText = "Geef Unfold toegang tot Bluetooth via de app-instellingen en zoek opnieuw.";
                return;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            StatusText = "Zoeken naar een Unfold Box (maximaal 15 seconden)…";
            _bluetoothService.DeviceDiscovered += OnDiscovered;
            await _bluetoothService.ScanAsync(cancellation.Token);
            StatusText = SelectedDevice is not null
                ? "Unfold Box geselecteerd. Verbinding wordt gestart."
                : Devices.Count == 0
                    ? "Geen Unfold Box gevonden. Controleer of de box aanstaat en dichtbij is. Probeer daarna opnieuw."
                    : "Tik op je Unfold Box om te verbinden.";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            StatusText = SelectedDevice is null
                ? "Zoeken gestopt. Je kunt een gevonden Unfold Box kiezen of opnieuw zoeken."
                : "Unfold Box geselecteerd. Verbinding wordt gestart.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BLE-apparaten zoeken mislukt.");
            StatusText = $"Zoeken mislukt: {ex.Message}";
        }
        finally
        {
            _bluetoothService.DeviceDiscovered -= OnDiscovered;
            _scanCancellation = null;
            IsScanning = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        var selected = SelectedDevice;
        if (selected is null)
        {
            throw new InvalidOperationException("Kies eerst een Unfold Box.");
        }
        IsConnecting = true;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _connectCancellation = cancellation;
        try
        {
            _scanCancellation?.Cancel();
            if (ScanCommand.ExecutionTask is { } scan)
            {
                await scan;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            StatusText = $"Verbinden met {selected.DisplayName}…";
            await _bluetoothService.ConnectAsync(selected.Id, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            IsChangingDevice = false;
            StatusText = $"Verbonden met {selected.DisplayName}.";
            Connected?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            StatusText = "Verbinden geannuleerd. Kies een Unfold Box of zoek opnieuw.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verbinding met {Id} mislukt.", selected.Id);
            StatusText = $"Verbinden mislukt: {ex.Message}";
        }
        finally
        {
            _connectCancellation = null;
            IsConnecting = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private async Task DisconnectAsync()
    {
        IsDisconnecting = true;
        DisconnectError = string.Empty;
        try
        {
            await _bluetoothService.DisconnectAsync();
            RefreshConnection();
            if (IsConnected)
            {
                throw new InvalidOperationException("De Unfold Box is nog verbonden.");
            }
            StatusText = "Verbinding verbroken. Kies of zoek een Unfold Box om opnieuw te verbinden.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verbinding verbreken mislukt.");
            RefreshConnection();
            DisconnectError = $"Verbinding verbreken mislukt: {ex.Message}";
        }
        finally
        {
            IsDisconnecting = false;
        }
    }

    public void CancelOperations()
    {
        _scanCancellation?.Cancel();
        _connectCancellation?.Cancel();
    }

    public async Task<bool> CancelPreparationAsync()
    {
        if (!CanCancelPreparation)
        {
            return false;
        }

        IsDisconnecting = true;
        DisconnectError = string.Empty;
        try
        {
            CancelOperations();
            if (ConnectCommand.ExecutionTask is { } connection)
            {
                await connection;
            }
            if (_bluetoothService.IsConnected)
            {
                await _bluetoothService.DisconnectAsync();
            }
            RefreshConnection();
            if (IsConnected)
            {
                throw new InvalidOperationException("De Unfold Box is nog verbonden.");
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verbinding verbreken bij annuleren van voorbereiding mislukt.");
            RefreshConnection();
            DisconnectError = $"Verbinding verbreken mislukt: {ex.Message}";
            return false;
        }
        finally
        {
            IsDisconnecting = false;
        }
    }

    private static async Task<bool> RequestBluetoothPermissionsAsync()
    {
        if (await Permissions.RequestAsync<Permissions.Bluetooth>() != PermissionStatus.Granted)
        {
            return false;
        }
        if (DeviceInfo.Platform == DevicePlatform.Android && !OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return await Permissions.RequestAsync<Permissions.LocationWhenInUse>() == PermissionStatus.Granted;
        }
        return true;
    }
}
