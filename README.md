# Christmas Unboxing Experience

De Android-app communiceert via Bluetooth Low Energy (BLE) met een ESP32.
De huidige test verstuurt een gesimuleerd event; de Hall-sensor is nog niet
aangesloten. De app speelt bij het openen een fullscreen video af.

## Hardware

| Component | Doel |
|---|---|
| ESP32 | BLE-controller |
| Android-telefoon | Ontvangt BLE-events en toont berichten |
| USB-datakabels | De ESP32 en telefoon aansluiten op de pc |
| A3144 Hall-sensor en magneet | Later: detecteren wanneer de doos opent |
| Dupont-draden en USB-powerbank | Later: sensor aansluiten en ESP32 voeden |

Het bord werd verwacht als een ESP32-C3 Super Mini, maar de uploadtool herkende
de aangesloten chip als **ESP32-S3**. Gebruik voor dit bord daarom de
**ESP32S3 Dev Module** in Arduino IDE. Controleer bij een ander bord de
daadwerkelijke chip en kies het bijbehorende bordtype. De eventuele aansluiting
van de Hall-sensor en de juiste GPIO zijn nog niet bevestigd: sluit de sensor
pas aan na controle van het exacte bord, de sensor en hun pinout.

## 1. Ontwikkelomgeving voor Android

Installeer op Windows de .NET 10 SDK, de .NET MAUI Android-workload en de Android
SDK. Zie de [installatie-instructies voor .NET Android](https://aka.ms/dotnet-android-install-sdk).
Installeer ook een JDK; [Microsoft OpenJDK 21](https://learn.microsoft.com/en-us/java/openjdk/download#openjdk-21)
is de gebruikte optie.

Bij de installatie van OpenJDK:

1. Laat **Modify PATH variable** ingeschakeld.
2. Schakel **Set or override JAVA_HOME variable** in via het pictogram met het
   rode kruisje en kies **Will be installed on local hard drive**.
3. Rond de installatie af, sluit alle VS Code-vensters en open VS Code opnieuw.

Controleer in een nieuwe PowerShell-terminal:

```powershell
$env:JAVA_HOME
Test-Path "$env:JAVA_HOME\bin\javac.exe"
javac -version
```

`JAVA_HOME` moet naar de JDK-hoofdmap wijzen, niet naar `bin`. Als de test
`True` geeft maar `javac` niet wordt gevonden, controleer dan bij **Windows
omgevingsvariabelen voor uw account bewerken** de gebruikersvariabele `Path`.
Voeg zo nodig `%JAVA_HOME%\bin` toe en herstart alle VS Code-vensters.

Bij fout **XA5300**: controleer of de melding over de Java SDK of de Android
SDK gaat. Installeer de ontbrekende SDK of maak de bestaande installatie
vindbaar. `JavaSdkDirectory` en `AndroidSdkDirectory` zijn MSBuild-eigenschappen
voor aangepaste paden. Stel ze zo nodig in voor de gebruikte buildomgeving;
voor een commandline-build kan bijvoorbeeld de JDK-hoofdmap met
`"-p:JavaSdkDirectory=$env:JAVA_HOME"` worden meegegeven. Gebruik geen vast
voorbeeldpad tenzij daar daadwerkelijk een JDK staat. Voer na het herstellen
van de configuratie in VS Code **.NET: Run Design-Time Build** uit.

## 2. ESP32 voorbereiden met Arduino IDE

Installeer [Arduino IDE](https://www.arduino.cc/en/software/) voor Windows.
Tijdens de installatie kunnen stuurprogramma's voor andere borden worden
aangeboden; die waren voor dit bord niet nodig toen het al als COM-poort werd
herkend.

1. Verbind de ESP32 met een USB-**datakabel** en open Windows **Apparaatbeheer**.
   Zoek onder **Poorten (COM & LPT)** het COM-nummer. Hier was dat `COM4`;
   op een andere pc kan het anders zijn.
2. Open Arduino IDE. Installeer via **Boards Manager** het pakket **esp32 by
   Espressif Systems**. Wacht tot de installatie volledig is afgerond.
3. Selecteer via **Tools > Board > esp32** het juiste bord. Voor het geteste
   apparaat is dit **ESP32S3 Dev Module**.
4. Selecteer via **Tools > Port** de COM-poort van de ESP32.

Als het ESP32-pakket niet in Boards Manager verschijnt, voeg dan in
**File > Preferences > Additional Boards Manager URLs** de officiële URL toe:

```text
https://espressif.github.io/arduino-esp32/package_esp32_index.json
```

Open Boards Manager opnieuw en zoek naar `esp32`.

### Tijdelijke BLE-testsketch

Plak de onderstaande code in Arduino IDE en klik op de **pijl naar rechts
(Upload)**. De IDE compileert eerst en schrijft daarna de firmware naar de
ESP32; uploaden vervangt de bestaande sketch op het bord. Wacht op **Done
uploading**. `Hash of data verified` bevestigt dat de geschreven data is
gecontroleerd.

**Naar de ESP32:** de gecompileerde testfirmware hieronder. Die adverteert
als `ChristmasBox` en verstuurt iedere 5 seconden de byte `1`. Er wordt geen
sensor uitgelezen.

**Naar de telefoon:** niets bij deze Arduino-upload; de Android-app wordt
afzonderlijk geïnstalleerd in stap 3.

```cpp
#include <BLEDevice.h>
#include <BLEServer.h>
#include <BLEUtils.h>
#include <BLE2902.h>

BLECharacteristic* eventCharacteristic;

void setup() {
  BLEDevice::init("ChristmasBox");

  BLEServer* server = BLEDevice::createServer();
  BLEService* service = server->createService(
    "12345678-1234-1234-1234-1234567890ab"
  );

  eventCharacteristic = service->createCharacteristic(
    "abcdefab-1234-1234-1234-abcdefabcdef",
    BLECharacteristic::PROPERTY_READ | BLECharacteristic::PROPERTY_NOTIFY
  );
  eventCharacteristic->addDescriptor(new BLE2902());

  service->start();

  BLEAdvertising* advertising = BLEDevice::getAdvertising();
  advertising->addServiceUUID(service->getUUID());
  advertising->start();
}

void loop() {
  uint8_t event = 1;
  eventCharacteristic->setValue(&event, 1);
  eventCharacteristic->notify();
  delay(5000);
}
```

De UUID's en de betekenis van byte `1` moeten overeenkomen met
[`BluetoothService`](ChristmasBox/Services/BluetoothService.cs) en
[`BoxEventType`](ChristmasBox/Models/BoxEventType.cs). Deze testsketch staat
alleen in deze README; bewaar hem desgewenst ook als sketch in Arduino IDE.

## 3. App op de Android-telefoon installeren

Gebruik voor de BLE-test een echte Android-telefoon: Android-emulators bieden
doorgaans geen bruikbare BLE-verbinding met de ESP32.

Schakel op de telefoon **Ontwikkelaarsopties** en **USB-foutopsporing** in.
Op de geteste Samsung Galaxy Z Flip6:

1. Open **Instellingen > Info telefoon > Softwaregegevens**.
2. Tik zeven keer op **Buildnummer** en voer zo nodig de pincode in.
3. Open **Instellingen > Ontwikkelaarsopties** en schakel
   **USB-foutopsporing** in.
4. Als de schakelaar grijs is, controleer dan **Beveiliging en privacy >
   Automatische blokkering**. Deze moest op het geteste toestel tijdelijk uit.
   Bij een beheerde werktelefoon kan organisatiebeleid gelden.

Verbind de telefoon met een USB-datakabel, ontgrendel hem en accepteer
**USB-foutopsporing toestaan**. Sluit eventuele Android-emulators zodat alleen
de telefoon als Android-doel beschikbaar is. Open PowerShell in de
repositorymap:

```powershell
cd .\ChristmasBox
dotnet build -f net10.0-android -t:Run
```

**Naar de telefoon:** `dotnet` bouwt de MAUI Android-app, installeert de app op
het geselecteerde Android-apparaat en start hem. **Naar de ESP32:** niets bij
deze stap; de Arduino-firmware blijft ongewijzigd.

Als de telefoon niet wordt gevonden, controleer de USB-kabel, de bevestiging op
de telefoon en, als de Android SDK op deze locatie staat:

```powershell
& "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe" devices
```

Bij een andere SDK-locatie gebruik je `platform-tools\adb.exe` uit die SDK.
Na installatie mag de telefoon van USB los; de ESP32 moet wel stroom blijven
krijgen, bijvoorbeeld via USB of een powerbank.

## 4. BLE-test uitvoeren

1. Laat de ESP32 met de testfirmware aanstaan. Schakel Bluetooth op de telefoon
   in en open de ChristmasBox-app.
2. Tik op **Verbinden** en accepteer de gevraagde Bluetooth-permissies.
3. Bij een succesvolle verbinding start binnen ongeveer 5 seconden de fullscreen
   video. De BLE-verbinding is eerder getest met de ESP32-S3 en de Android-telefoon;
   de videoweergave moet op het toestel worden gecontroleerd.

**Over de lucht:** de ESP32 stuurt BLE-notificaties met byte `1`; de app op de
telefoon vertaalt die naar videomodus. Er wordt hierbij geen nieuwe firmware
of app geïnstalleerd.

### Definitief BLE-protocol en videoweergave

- `1 = BOX_OPENED`: `BoxState.Playing`, alle status-UI verdwijnt en de video
  start vanaf positie 0, met geluid en zonder playback controls.
- Herhaalde OPEN-notificaties tijdens dezelfde opening starten de video niet opnieuw.
- `2 = BOX_CLOSED`: de speler stopt en reset naar positie 0. De app keert terug
  naar `BoxState.Waiting` met **Waiting for Christmas...**.
- Na de volgende CLOSE → OPEN begint de video opnieuw bij 0.
- Aan het natuurlijke video-einde blijft de videomodus actief tot CLOSE,
  zonder automatisch herhalen; het scherm wordt dan niet langer wakker gehouden.
- Bij verlaten van het scherm of achtergrondmodus stopt de video. Een
  afspeelfout wordt gelogd en zichtbaar gemaakt op het statusscherm.

De app speelt [Avicii.mp4](ChristmasBox/Resources/Raw/Avicii.mp4) af.
Hij wordt als `MauiAsset` verpakt en vooraf naar de app-opslag gekopieerd:
`MediaSource.FromFile` vereist een fysiek bestandspad, geen assetnaam.
Om een andere video te gebruiken, plaats je die in `ChristmasBox/Resources/Raw`
en pas je `VideoFileName` in `MainPage.xaml.cs` aan de exacte bestandsnaam aan.
Een bestand in `ChristmasBox/video` wordt niet automatisch in de app verpakt.
De bron blijft geladen tussen openingen; Android `MediaElement.Stop()` voert
intern ook `SeekTo(0)` uit. Hierdoor is geen asynchrone seek nodig die een
volgend CLOSE/OPEN-event zou kunnen inhalen.

[BluetoothService](ChristmasBox/Services/BluetoothService.cs) publiceert uitsluitend
protocol-events. [MainViewModel](ChristmasBox/ViewModels/MainViewModel.cs) verwerkt
die op de main thread en beheert de toestand.
[MainPage](ChristmasBox/Views/MainPage.xaml.cs) bestuurt de `MediaElement`.
[MainActivity](ChristmasBox/Platforms/Android/MainActivity.cs) verbergt tijdens
videomodus de Android-systeembalken en gebruikt `WindowManagerFlags.KeepScreenOn`.
De navigatiebalk is verborgen en de video gebruikt `AspectFill`.

NuGet: `CommunityToolkit.Maui` 14.0.1, `CommunityToolkit.Maui.MediaElement` 8.0.1,
en de bestaande `CommunityToolkit.Mvvm` 8.4.2. De echte properties heten
`ShouldAutoPlay` en `ShouldShowPlaybackControls`; beide staan op `False`.
Achtergrondweergave en een media-foreground-service zijn niet ingeschakeld.
De bestaande minimumversie API 21 blijft behouden. Op Android 5–7 blijft BLE
beschikbaar, maar OPEN toont **Video vereist Android 8.0 of hoger.**
De MediaElement-handler en de speler worden alleen vanaf API 26 aangemaakt.

Controleer op een echte telefoon: CLOSE → OPEN → herhaalde OPEN → CLOSE →
OPEN, inclusief een snelle OPEN/CLOSE tijdens het voorbereiden van de video.
Controleer positie 0 bij iedere nieuwe opening, onmiddellijk stoppen, geluid,
fullscreen, geen dimmen tijdens playback en herstel van de systeembalken na CLOSE.
De tijdelijke testsketch hierboven verstuurt alleen OPEN en test dus geen CLOSE.

## Na het testen

Op de geteste Samsung Galaxy Z Flip6:

1. Sluit de ChristmasBox-app. De app blijft op de telefoon geïnstalleerd.
2. Open **Instellingen > Ontwikkelaarsopties** en schakel
   **USB-foutopsporing** uit als die nog aanstaat. Op het geteste toestel
   schakelde deze automatisch uit na 30 minuten.
3. Als je Automatische blokkering had uitgezet, open dan **Instellingen >
   Beveiliging en privacy > Automatische blokkering** en schakel die weer in.
4. Zet Bluetooth eventueel uit als je het niet meer nodig hebt.

De telefoon mag worden losgekoppeld van USB. Je kunt ook de ESP32 loskoppelen
van de voeding; de geüploade firmware blijft op het bord staan. Voor een
volgende BLE-test volstaat het de ESP32 weer stroom te geven en de app te
openen. USB-foutopsporing is pas weer nodig om de app via USB vanaf de pc bij
te werken.

## Troubleshooting

- **Geen COM-poort:** leds bewijzen alleen dat het bord stroom krijgt. Probeer
  een andere USB-datakabel en pc-poort. Zet het bord zo nodig in downloadmodus:
  houd **BOOT** ingedrukt, druk kort op **RESET/RST** en laat **BOOT** los.
  Dit wist op zichzelf geen firmware.
- **COM-poort verschijnt en verdwijnt:** controleer de kabel en verbinding.
  Kijk welke poort verdwijnt wanneer je het bord loskoppelt en weer verschijnt
  wanneer je het aansluit. Het COM-nummer kan veranderen.
- **Geen borden in het selectievenster:** wacht tot de bordenlijst geladen is,
  of selecteer via **Tools > Board > esp32**. Controleer in Boards Manager of
  het ESP32-pakket geïnstalleerd is. Sluit Arduino IDE zo nodig volledig en
  open het opnieuw.
- **`This chip is ESP32-S3, not ESP32-C3`:** controleer of de geselecteerde
  COM-poort echt van het ESP32-bord is. Kies voor de herkende S3
  **ESP32S3 Dev Module** en upload opnieuw.
- **`Compiling sketch` blijft zichtbaar:** de eerste compilatie kan enkele
  minuten duren. Het vinkje compileert alleen; de pijl compileert én uploadt.
  Controleer de uitvoer op een fout als het niet verdergaat.
- **App vindt `ChristmasBox` niet:** controleer of de upload voltooid is,
  Bluetooth en de permissies aanstaan en de ESP32 stroom krijgt. Druk kort op
  **RESET** en probeer opnieuw; dit hielp bij de uitgevoerde test. Met
  **nRF Connect for Mobile** kun je controleren of `ChristmasBox` of de
  service-UUID zichtbaar is. De melding in de app kan ook verschijnen als
  verbinden na het vinden van een apparaat mislukt.
