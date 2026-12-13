namespace ChristmasBox.Models;

public sealed record BleDeviceOption(Guid Id, string Name, int Rssi)
{
    public string ShortId => Id.ToString()[^8..];

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? $"Unfold {ShortId}" : Name;

    public string Details => $"ID: {Id} · Signaal: {(Rssi == 0 ? "onbekend" : Rssi >= -65 ? "sterk" : Rssi >= -85 ? "redelijk" : "zwak")}";
}
