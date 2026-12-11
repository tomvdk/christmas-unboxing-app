Je bent een senior .NET MAUI developer.

Genereer een volledig werkende boilerplate voor een Android-only .NET MAUI app genaamd "ChristmasBox".

Doel:
- Verbinden met een ESP32-C3 via Bluetooth Low Energy (BLE).
- Luisteren naar notificaties op een BLE Characteristic.
- Wanneer de ESP32 een bytewaarde 1 verstuurt, moet de app een scherm tonen met "🎄 Merry Christmas 🎄".
- De oplossing moet eenvoudig uitbreidbaar zijn naar het afspelen van audio en video.

Technische vereisten:

Platform:
- .NET MAUI 9
- Android
- C#
- MVVM patroon

BLE:
- Gebruik Plugin.BLE NuGet package.
- Service UUID:
  12345678-1234-1234-1234-1234567890ab
- Characteristic UUID:
  abcdefab-1234-1234-1234-abcdefabcdef

Architectuur:
- Services/BluetoothService.cs
- ViewModels/MainViewModel.cs
- Views/MainPage.xaml
- Models indien nodig

BluetoothService moet:
- Apparaten scannen.
- Automatisch verbinden met een apparaat met naam:
  ChristmasBox
- Characteristic ophalen.
- Notificaties registreren.
- Event publiceren wanneer een bericht ontvangen wordt.

MainViewModel moet:
- Verbonden status tonen.
- Huidige statustekst bevatten.
- Reageren op BLE events.

UI:

Toon:
- Verbonden / Niet verbonden
- Een knop "Verbinden"
- Groot berichtencentrum

Beginstatus:

"Waiting for Christmas..."

Wanneer bytewaarde 1 ontvangen wordt:

"🎄 MERRY CHRISTMAS 🎄"

Gebruik:
- CommunityToolkit.Mvvm
- ObservableProperty
- RelayCommand

Android:
- Voeg alle noodzakelijke BLE permissies toe voor Android 12+.
- Toon waar deze in AndroidManifest.xml moeten komen.

Codevereisten:
- Lever volledige bestanden.
- Geen pseudo-code.
- Gebruik dependency injection in MauiProgram.cs.
- Voeg comments toe op belangrijke plaatsen.

Genereer de bestanden één voor één in deze volgorde:

1. MauiProgram.cs
2. BluetoothService.cs
3. MainViewModel.cs
4. MainPage.xaml
5. MainPage.xaml.cs
6. AndroidManifest.xml wijzigingen
7. NuGet packages die moeten geïnstalleerd worden

Zorg dat de oplossing compileert zonder extra aanpassingen.
