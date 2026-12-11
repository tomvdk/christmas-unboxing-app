using ChristmasBox.Models;
using Microsoft.Extensions.Logging;
using Plugin.BLE;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;

namespace ChristmasBox.Services;

/// <summary>
/// BLE-service op basis van Plugin.BLE.
/// Scant naar de ESP32-C3 ("ChristmasBox"), verbindt automatisch en luistert
/// naar notificaties op de event-characteristic. Elke ontvangen byte wordt
/// vertaald naar een <see cref="BoxEventType"/> en gepubliceerd via
/// <see cref="BoxEventReceived"/>, zodat er later eenvoudig extra triggers
/// (video, muziek, foto's, ...) toegevoegd kunnen worden.
/// </summary>
public sealed class BluetoothService : IBluetoothService
{
    // Naam waarmee de ESP32-C3 zichzelf adverteert.
    private const string DeviceName = "ChristmasBox";

    // UUID's zoals geconfigureerd op de ESP32.
    private static readonly Guid ServiceUuid = Guid.Parse("12345678-1234-1234-1234-1234567890ab");
    private static readonly Guid CharacteristicUuid = Guid.Parse("abcdefab-1234-1234-1234-abcdefabcdef");

    private const int ScanTimeoutMs = 15_000;

    private readonly IBluetoothLE _bluetoothLe;
    private readonly IAdapter _adapter;
    private readonly ILogger<BluetoothService> _logger;

    private IDevice? _device;
    private ICharacteristic? _characteristic;

    public BluetoothService(ILogger<BluetoothService> logger)
    {
        _logger = logger;
        _bluetoothLe = CrossBluetoothLE.Current;
        _adapter = _bluetoothLe.Adapter;
        _adapter.ScanTimeout = ScanTimeoutMs;

        // Verbindingsverlies detecteren zodat de UI correct geüpdatet wordt.
        _adapter.DeviceDisconnected += OnDeviceDisconnected;
        _adapter.DeviceConnectionLost += OnDeviceConnectionLost;
    }

    public bool IsConnected => _device is { State: DeviceState.Connected };

    public event EventHandler<BoxEventReceivedEventArgs>? BoxEventReceived;

    public event EventHandler<bool>? ConnectionStateChanged;

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
        {
            return true;
        }

        if (!_bluetoothLe.IsOn)
        {
            _logger.LogWarning("Bluetooth staat uit.");
            return false;
        }

        try
        {
            // 1. Scannen naar het apparaat met de juiste naam.
            var device = await ScanForDeviceAsync(cancellationToken);
            if (device is null)
            {
                _logger.LogWarning("Geen apparaat met naam '{Name}' gevonden.", DeviceName);
                return false;
            }

            // 2. Verbinden.
            await _adapter.ConnectToDeviceAsync(device, cancellationToken: cancellationToken);
            _device = device;

            // 3. Service en characteristic ophalen.
            var service = await device.GetServiceAsync(ServiceUuid, cancellationToken);
            if (service is null)
            {
                _logger.LogError("Service {Uuid} niet gevonden.", ServiceUuid);
                await DisconnectAsync();
                return false;
            }

            var characteristic = await service.GetCharacteristicAsync(CharacteristicUuid);
            if (characteristic is null)
            {
                _logger.LogError("Characteristic {Uuid} niet gevonden.", CharacteristicUuid);
                await DisconnectAsync();
                return false;
            }

            // 4. Notificaties registreren.
            characteristic.ValueUpdated += OnCharacteristicValueUpdated;
            await characteristic.StartUpdatesAsync(cancellationToken);
            _characteristic = characteristic;

            ConnectionStateChanged?.Invoke(this, true);
            _logger.LogInformation("Verbonden met {Name}.", DeviceName);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verbinden met {Name} mislukt.", DeviceName);
            await DisconnectAsync();
            return false;
        }
    }

    public async Task DisconnectAsync()
    {
        try
        {
            if (_characteristic is not null)
            {
                _characteristic.ValueUpdated -= OnCharacteristicValueUpdated;
                try
                {
                    await _characteristic.StopUpdatesAsync();
                }
                catch
                {
                    // Verbinding kan al weg zijn; opruimen mag niet falen.
                }

                _characteristic = null;
            }

            if (_device is not null)
            {
                await _adapter.DisconnectDeviceAsync(_device);
                _device.Dispose();
                _device = null;
            }
        }
        finally
        {
            ConnectionStateChanged?.Invoke(this, false);
        }
    }

    /// <summary>Scant en geeft het eerste apparaat terug dat "ChristmasBox" heet.</summary>
    private async Task<IDevice?> ScanForDeviceAsync(CancellationToken cancellationToken)
    {
        // Misschien is het apparaat al bekend/verbonden bij het OS.
        var known = _adapter.GetSystemConnectedOrPairedDevices(new[] { ServiceUuid })
            .FirstOrDefault(d => d.Name == DeviceName);
        if (known is not null)
        {
            return known;
        }

        var tcs = new TaskCompletionSource<IDevice?>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnDeviceDiscovered(object? sender, DeviceEventArgs args)
        {
            if (args.Device.Name == DeviceName)
            {
                tcs.TrySetResult(args.Device);
            }
        }

        _adapter.DeviceDiscovered += OnDeviceDiscovered;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(ScanTimeoutMs);

            var scanTask = _adapter.StartScanningForDevicesAsync(cancellationToken: timeoutCts.Token);

            // Wachten tot het apparaat gevonden is of de scan (timeout) afloopt.
            var completed = await Task.WhenAny(tcs.Task, scanTask);
            if (completed == tcs.Task)
            {
                await _adapter.StopScanningForDevicesAsync();
                return await tcs.Task;
            }

            return null;
        }
        finally
        {
            _adapter.DeviceDiscovered -= OnDeviceDiscovered;
        }
    }

    /// <summary>Vertaalt de ontvangen bytewaarde naar een BoxEventType en publiceert het event.</summary>
    private void OnCharacteristicValueUpdated(object? sender, CharacteristicUpdatedEventArgs args)
    {
        var value = args.Characteristic.Value;
        if (value is not { Length: > 0 })
        {
            return;
        }

        var rawValue = value[0];
        var eventType = Enum.IsDefined(typeof(BoxEventType), rawValue)
            ? (BoxEventType)rawValue
            : BoxEventType.Unknown;

        _logger.LogInformation("BLE event ontvangen: {Raw} -> {Event}", rawValue, eventType);
        BoxEventReceived?.Invoke(this, new BoxEventReceivedEventArgs(eventType, rawValue));
    }

    private void OnDeviceDisconnected(object? sender, DeviceEventArgs args)
    {
        if (args.Device.Id == _device?.Id)
        {
            _characteristic = null;
            _device = null;
            ConnectionStateChanged?.Invoke(this, false);
        }
    }

    private void OnDeviceConnectionLost(object? sender, DeviceErrorEventArgs args)
    {
        if (args.Device.Id == _device?.Id)
        {
            _logger.LogWarning("Verbinding verloren: {Error}", args.ErrorMessage);
            _characteristic = null;
            _device = null;
            ConnectionStateChanged?.Invoke(this, false);
        }
    }
}
