namespace ChristmasBox.Models;

/// <summary>
/// De events die de ESP32-S3 via BLE kan versturen.
/// De numerieke waarde komt overeen met de bytewaarde op de characteristic.
/// </summary>
public enum BoxEventType : byte
{
    Unknown = 0,
    BoxOpened = 1,
    BoxClosed = 2,
}
