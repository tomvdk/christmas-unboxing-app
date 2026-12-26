using ChristmasBox.Models;

namespace ChristmasBox.Services;

/// <summary>
/// Abstractie van de BLE-communicatie met de ChristmasBox (ESP32-S3).
/// </summary>
public interface IBluetoothService
{
    /// <summary>True wanneer er een actieve verbinding met de ChristmasBox is.</summary>
    bool IsConnected { get; }

    BleDeviceOption? ConnectedDevice { get; }

    event EventHandler<BleDeviceOption>? DeviceDiscovered;

    /// <summary>Wordt gepubliceerd wanneer de ESP32 een event-byte stuurt.</summary>
    event EventHandler<BoxEventReceivedEventArgs>? BoxEventReceived;

    /// <summary>Wordt gepubliceerd wanneer de verbindingsstatus wijzigt (true = verbonden).</summary>
    event EventHandler<bool>? ConnectionStateChanged;

    Task ScanAsync(CancellationToken cancellationToken = default);

    Task ConnectAsync(Guid deviceId, CancellationToken cancellationToken = default);

    /// <summary>Verbreekt de verbinding en ruimt alle BLE-resources op.</summary>
    Task DisconnectAsync();
}
