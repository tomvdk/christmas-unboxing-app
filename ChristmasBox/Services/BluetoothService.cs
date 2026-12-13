using ChristmasBox.Models;
using Microsoft.Extensions.Logging;
using Plugin.BLE;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;

namespace ChristmasBox.Services;

public sealed class BluetoothService : IBluetoothService
{
    private static readonly Guid ServiceUuid = Guid.Parse("09339724-f7dc-4a1e-a77d-0918459e7a24");
    private static readonly Guid CharacteristicUuid = Guid.Parse("1743902b-4379-4c3b-b221-6b7bb74d76b2");
    private readonly IBluetoothLE _bluetoothLe;
    private readonly IAdapter _adapter;
    private readonly ILogger<BluetoothService> _logger;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private readonly Dictionary<Guid, IDevice> _discoveredDevices = new();
    private IDevice? _device;
    private ICharacteristic? _characteristic;
    private bool _notificationsReady;

    public BluetoothService(ILogger<BluetoothService> logger)
        : this(CrossBluetoothLE.Current, CrossBluetoothLE.Current.Adapter, logger)
    {
    }

    public BluetoothService(IBluetoothLE bluetoothLe, IAdapter adapter, ILogger<BluetoothService> logger)
    {
        _logger = logger;
        _bluetoothLe = bluetoothLe;
        _adapter = adapter;
        _adapter.ScanTimeout = 15_000;
        _adapter.DeviceDisconnected += OnDeviceDisconnected;
        _adapter.DeviceConnectionLost += OnDeviceConnectionLost;
    }

    public bool IsConnected => _notificationsReady && _device is { State: DeviceState.Connected };

    public BleDeviceOption? ConnectedDevice => IsConnected && _device is { } device ? ToOption(device) : null;

    public event EventHandler<BleDeviceOption>? DeviceDiscovered;
    public event EventHandler<BoxEventReceivedEventArgs>? BoxEventReceived;
    public event EventHandler<bool>? ConnectionStateChanged;

    public async Task ScanAsync(CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        void OnDiscovered(object? sender, DeviceEventArgs args)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            lock (_discoveredDevices)
            {
                _discoveredDevices[args.Device.Id] = args.Device;
            }
            DeviceDiscovered?.Invoke(this, ToOption(args.Device));
        }

        try
        {
            EnsureBluetoothOn();
            lock (_discoveredDevices)
            {
                _discoveredDevices.Clear();
                if (IsConnected && _device is { } current)
                {
                    _discoveredDevices[current.Id] = current;
                }
            }
            if (ConnectedDevice is { } connected)
            {
                DeviceDiscovered?.Invoke(this, connected);
            }

            _adapter.DeviceDiscovered += OnDiscovered;
            _adapter.DeviceAdvertised += OnDiscovered;
            await _adapter.StartScanningForDevicesAsync(
                new ScanFilterOptions { ServiceUuids = new[] { ServiceUuid } },
                cancellationToken: cancellationToken);
        }
        finally
        {
            _adapter.DeviceDiscovered -= OnDiscovered;
            _adapter.DeviceAdvertised -= OnDiscovered;
            try
            {
                if (_adapter.IsScanning)
                {
                    await _adapter.StopScanningForDevicesAsync();
                }
            }
            finally
            {
                _operationLock.Release();
            }
        }
    }

    public async Task ConnectAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            EnsureBluetoothOn();
            if (IsConnected && _device?.Id == deviceId)
            {
                return;
            }

            IDevice device;
            lock (_discoveredDevices)
            {
                device = _discoveredDevices.TryGetValue(deviceId, out var found)
                    ? found
                    : throw new InvalidOperationException("Dit apparaat is niet meer beschikbaar. Zoek opnieuw.");
            }
            await DisconnectCoreAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                _device = device;
                await _adapter.ConnectToDeviceAsync(device, cancellationToken: timeout.Token);
                var service = await device.GetServiceAsync(ServiceUuid, timeout.Token)
                    ?? throw new InvalidOperationException("Dit apparaat heeft geen compatibele Unfold-service.");
                var characteristic = await service.GetCharacteristicAsync(CharacteristicUuid)
                    ?? throw new InvalidOperationException("Dit apparaat heeft geen compatibele Unfold-event-characteristic.");
                if (!characteristic.CanUpdate)
                {
                    throw new InvalidOperationException("Dit apparaat ondersteunt geen open-/sluitnotificaties.");
                }

                _characteristic = characteristic;
                characteristic.ValueUpdated += OnCharacteristicValueUpdated;
                await characteristic.StartUpdatesAsync(timeout.Token);
                timeout.Token.ThrowIfCancellationRequested();
                if (_device != device || device.State != DeviceState.Connected)
                {
                    throw new InvalidOperationException("De verbinding is tijdens het verbinden verbroken.");
                }
                _notificationsReady = true;
                ConnectionStateChanged?.Invoke(this, true);
                _logger.LogInformation("Verbonden met {Name} ({Id}).", device.Name, device.Id);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                await DisconnectCoreAsync();
                throw new TimeoutException("Verbinden duurt te lang. Controleer de voeding en probeer opnieuw.");
            }
            catch
            {
                await DisconnectCoreAsync();
                throw;
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _operationLock.WaitAsync();
        try
        {
            await DisconnectCoreAsync();
        }
        finally
        {
            _operationLock.Release();
        }
    }

    private async Task DisconnectCoreAsync()
    {
        var characteristic = _characteristic;
        var device = _device;
        _characteristic = null;
        _device = null;
        _notificationsReady = false;
        if (characteristic is not null)
        {
            characteristic.ValueUpdated -= OnCharacteristicValueUpdated;
            try
            {
                await characteristic.StopUpdatesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BLE-notificaties stoppen tijdens disconnect mislukt.");
            }
        }
        try
        {
            if (device is not null)
            {
                await _adapter.DisconnectDeviceAsync(device);
            }
        }
        finally
        {
            ConnectionStateChanged?.Invoke(this, false);
        }
    }

    private void EnsureBluetoothOn()
    {
        if (!_bluetoothLe.IsOn)
        {
            throw new InvalidOperationException("Bluetooth staat uit. Schakel Bluetooth in en zoek opnieuw.");
        }
    }

    private static BleDeviceOption ToOption(IDevice device) => new(device.Id, device.Name ?? string.Empty, device.Rssi);

    private void OnCharacteristicValueUpdated(object? sender, CharacteristicUpdatedEventArgs args)
    {
        if (!_notificationsReady || args.Characteristic != _characteristic)
        {
            return;
        }
        var value = args.Characteristic.Value;
        if (value is not { Length: > 0 })
        {
            return;
        }
        var rawValue = value[0];
        var eventType = Enum.IsDefined(typeof(BoxEventType), rawValue) ? (BoxEventType)rawValue : BoxEventType.Unknown;
        _logger.LogInformation("BLE event ontvangen: {Raw} -> {Event}", rawValue, eventType);
        BoxEventReceived?.Invoke(this, new BoxEventReceivedEventArgs(eventType, rawValue));
    }

    private void OnDeviceDisconnected(object? sender, DeviceEventArgs args) => ClearDisconnectedDevice(args.Device);

    private void OnDeviceConnectionLost(object? sender, DeviceErrorEventArgs args)
    {
        if (args.Device.Id == _device?.Id)
        {
            _logger.LogWarning("Verbinding verloren: {Error}", args.ErrorMessage);
            ClearDisconnectedDevice(args.Device);
        }
    }

    private void ClearDisconnectedDevice(IDevice device)
    {
        if (device.Id != _device?.Id)
        {
            return;
        }
        if (_characteristic is { } characteristic)
        {
            characteristic.ValueUpdated -= OnCharacteristicValueUpdated;
        }
        _characteristic = null;
        _device = null;
        _notificationsReady = false;
        ConnectionStateChanged?.Invoke(this, false);
    }
}
