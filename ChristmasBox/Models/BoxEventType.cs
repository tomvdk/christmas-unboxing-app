namespace ChristmasBox.Models;

/// <summary>
/// De events die de ESP32-C3 via BLE kan versturen.
/// De numerieke waarde komt overeen met de bytewaarde op de characteristic.
/// Nieuwe triggers toevoegen = hier een waarde toevoegen + afhandelen in de ViewModel.
/// </summary>
public enum BoxEventType : byte
{
    Unknown = 0,
    MerryChristmas = 1,
    PlayVideo = 2,
    PlayMusic = 3,
    ShowPhotos = 4,
}
