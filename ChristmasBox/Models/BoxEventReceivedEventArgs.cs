namespace ChristmasBox.Models;

/// <summary>
/// Event-payload die door de BluetoothService gepubliceerd wordt
/// wanneer de ESP32 een notificatie stuurt.
/// </summary>
public sealed class BoxEventReceivedEventArgs : EventArgs
{
    public BoxEventReceivedEventArgs(BoxEventType eventType, byte rawValue)
    {
        EventType = eventType;
        RawValue = rawValue;
    }

    /// <summary>Het herkende event (of Unknown bij een onbekende bytewaarde).</summary>
    public BoxEventType EventType { get; }

    /// <summary>De originele bytewaarde, handig voor debugging/logging.</summary>
    public byte RawValue { get; }
}
