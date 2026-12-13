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
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private bool _isConnecting;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyPropertyChangedFor(nameof(SelectionText))]
    private BleDeviceOption? _selectedDevice;

    [ObservableProperty]
    private string _statusText = "Zoek een Unfold-apparaat in de buurt.";

    [ObservableProperty]
    private bool _needsPermissionSettings;

    public DeviceSelectionViewModel(IBluetoothService bluetoothService, ILogger<DeviceSelectionViewModel> logger)
    {
        _bluetoothService = bluetoothService;
        _logger = logger;
    }

    public ObservableCollection<BleDeviceOption> Devices { get; } = new();
    public bool CanSelectDevice => !IsConnecting;
    public string SelectionText => SelectedDevice is { } selected
        ? $"Verbinden met {selected.DisplayName} ({selected.ShortId})?"
        : "Selecteer een apparaat en bevestig met Verbinden.";
    public event EventHandler? Connected;

    private bool CanScan() => !IsScanning && !IsConnecting;
    private bool CanConnect() => SelectedDevice is not null && !IsConnecting;
    private bool CanStopScan() => IsScanning;

    [RelayCommand(CanExecute = nameof(CanStopScan))]
    private void StopScan() => _scanCancellation?.Cancel();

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
                StatusText = "Bluetooth-permissies geweigerd. Geef toestemming via de app-instellingen en zoek opnieuw.";
                return;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            StatusText = "Zoeken naar Unfold-apparaten (maximaal 15 seconden)…";
            _bluetoothService.DeviceDiscovered += OnDiscovered;
            await _bluetoothService.ScanAsync(cancellation.Token);
            StatusText = Devices.Count == 0
                ? "Geen Unfold-apparaat gevonden. Controleer de voeding, afstand en firmware en zoek opnieuw."
                : "Selecteer een apparaat en bevestig met Verbinden.";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            StatusText = "Zoeken gestopt. Je kunt een gevonden apparaat kiezen of opnieuw zoeken.";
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
            throw new InvalidOperationException("Selecteer eerst een apparaat.");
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
            StatusText = $"Verbonden met {selected.DisplayName}.";
            Connected?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            StatusText = "Verbinden geannuleerd. Kies een apparaat of zoek opnieuw.";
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

    public void CancelOperations()
    {
        _scanCancellation?.Cancel();
        _connectCancellation?.Cancel();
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
