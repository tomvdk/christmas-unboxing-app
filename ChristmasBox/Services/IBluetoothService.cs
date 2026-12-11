using ChristmasBox.Models;

namespace ChristmasBox.Services;

/// <summary>
/// Abstractie van de BLE-communicatie met de ChristmasBox (ESP32-S3).
/// </summary>
public interface IBluetoothService
{
    /// <summary>True wanneer er een actieve verbinding met de ChristmasBox is.</summary>
    bool IsConnected { get; }

    /// <summary>Wordt gepubliceerd wanneer de ESP32 een event-byte stuurt.</summary>
    event EventHandler<BoxEventReceivedEventArgs>? BoxEventReceived;

    /// <summary>Wordt gepubliceerd wanneer de verbindingsstatus wijzigt (true = verbonden).</summary>
    event EventHandler<bool>? ConnectionStateChanged;

    /// <summary>
    /// Scant naar een apparaat met de naam "ChristmasBox", verbindt automatisch,
    /// haalt de characteristic op en registreert notificaties.
    /// </summary>
    /// <returns>True wanneer de verbinding en notificatie-registratie gelukt zijn.</returns>
    Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Verbreekt de verbinding en ruimt alle BLE-resources op.</summary>
    Task DisconnectAsync();
}
