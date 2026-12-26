# Unfold

**Every gift has a story.**

Unfold is een Android-app voor het onthullen van persoonlijke verhalen bij
verjaardagen, kerst en uitnodigingen. Je maakt en beheert verhalen in een
lokale bibliotheek. Een wizard helpt je gelegenheid, sfeer, video en persoonlijke
boodschap te kiezen. Een opgeslagen verhaal kan afzonderlijk worden voorbereid
voor een BLE-doos, met de bestaande Bluetooth- en afspeellogica.

## Huidige functionaliteit

- **Camera PoC:** de knop op **Mijn verhalen** is alleen zichtbaar in Debug;
  in Release is deze verborgen. Selecteer
  een catalogusvideo of kies via **Kies MP4** direct een lokaal bestand.
  Een lokale selectie wordt alleen tijdelijk in de app-cache geplaatst, niet
  toegevoegd aan de videocatalogus; een verhaal is niet nodig. Kies na
  toestemming **Test opname + video** om de video fullscreen met geluid af te
  spelen tijdens een camera-opname. Het optionele **Cameravoorbeeld** staat
  standaard uit; **Met geluid** vereist ook microfoonpermissie en toestemming
  voor geluid. Het voorbeeld krijgt pas na de bevestigde opnamestart een
  cameraoppervlak. **Stop opname** verbergt het voorbeeld en stopt de opname,
  maar laat de video doorspelen. De opname loopt na het video-einde door tot
  **Stop opname** of **Sluiten**. **Bekijk opname** speelt de nieuwste lokale testopname af en
  toont duur en bestandsgrootte, of meldt een ongeldige opname. Hardwaretests
  blijven nodig om de gelijktijdige werking en preview-levenscyclus op beide
  doelapparaten te bevestigen.
  Camera-opnames hebben een exclusieve sessie en worden met een unieke naam
  in de privé-appmap opgeslagen; finalisatie moet voltooid zijn voordat een
  volgende opname kan beginnen.
- **Capture the Moment:** optionele reactieopname in Debug en Release. Opname
  staat bij iedere nieuwe voorbereiding uit. Schakel **Reactie opnemen** in,
  kies **Zonder geluid** (standaard) of **Met geluid**, en bevestig dat de
  ontvanger vooraf is geïnformeerd en mondeling heeft toegestemd, inclusief
  geluid indien gekozen. Dit is een verklaring van de voorbereider; de app
  verifieert de toestemming niet zelfstandig. Controleer daarna de camera
  voordat je klaarmaakt. De modus of toestemming wordt niet bij het verhaal
  opgeslagen. De app controleert camera- en zo nodig microfoonpermissie vóór
  gereedstand en bij de opname. Bij weigering kun je opname uitschakelen of
  expliciet **Zonder geluid** kiezen, opnieuw toestemming bevestigen en de
  controle herhalen. Zonder zichtbare indicator wordt niet opgenomen en blijft
  het verhaal normaal afspelen. De indicator toont voorbereiding, opname,
  stoppen en eventuele onbeschikbaarheid; het vierkante stopicoon stopt de opname
  zonder het verhaal te stoppen en schakelt opname voor de sessie uit.
  De microfoon kan ook het geluid van de video uit de luidsprekers opnemen.

  Een geaccepteerde OPEN start de opname onafhankelijk van de video; de opname
  loopt door op het eindscherm en CLOSE reset de speler zonder te wachten op
  finalisatie of publicatie. Android 10 en hoger publiceren de afgeronde MP4
  via MediaStore in `Movies/Unfold`; hiervoor is geen opslagpermissie nodig.
  Tijdens het kopiëren blijft de galerij-opname verborgen. De privé-opname in
  `no_backup/reactions` wordt pas verwijderd na gecontroleerde publicatie.
  Bij fouten blijft de privé-opname bewaard en verschijnt een melding.
  Android 9 en lager hebben voor publieke opslag een aparte legacy-oplossing en
  publiceren nog niet automatisch. Logcat-tag `UnfoldRecording` meldt de status.
  De Camera PoC blijft zijn eigen opnames bekijken.

  Unfold uploadt deze video's niet. Galerij-apps kunnen ze wel volgens de
  instellingen van het apparaat onafhankelijk naar de cloud back-uppen.

  Een productie-cameravoorbeeld is uitsluitend voor gecontroleerde hardwaretests
  beschikbaar en staat bij een normale start uit, in zowel Debug als Release.
  Sluit de app eerst volledig en start een installatie vanaf een ontwikkelcomputer met:

  ```powershell
  adb shell am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p com.companyname.christmasbox --ez unfold_preview_test true
  ```

  Bereid daarna een verhaal voor en doorloop de bestaande opnamekeuze,
  toestemmingsverklaring en permissiecontroles. Licht de ontvanger vooraf ook
  in dat het camerabeeld zichtbaar zal zijn. De preview verschijnt pas na
  bevestigde opnamestart, met een rode opnamecirkel linksboven en een vierkante
  stopknop rechtsonder in het beeld. De preview en bediening verdwijnen bij
  stoppen of annuleren; zonder preview blijft de bestaande opname-indicator
  beschikbaar. Sluit de app volledig en start deze normaal om de testgate weer
  uit te zetten. De bestaande opname blijft ook zonder preview beschikbaar.
  Een previewfout kan de opname laten stoppen zonder de video te onderbreken.
  De preview is nog niet gevalideerd op de Galaxy Tab A7 en mag niet standaard
  worden ingeschakeld voordat die hardwarevalidatie geslaagd is.

  Test op beide doelapparaten ook snelle OPEN/CLOSE, geweigerde toestemming,
  verbroken Bluetooth, afsluiten, achtergrond en een nog lopende finalisatie.
  Controleer daarbij beeld, geluid van het verhaal, indicator en de afspeelbare
  reactie-MP4. Test de productintegratie in Debug en Release op de Galaxy
  Z Flip6 en de Galaxy Tab A7, inclusief beide audiomodi, spraak en de
  aanwezigheid van een geluidsspoor.
- **Mijn verhalen:** maak, open, bewerk, dupliceer en verwijder verhalen.
  Verwijderen vraagt bevestiging en verwijdert de video niet.
- **Voorbereiden:** kies een opgeslagen verhaal, verbind een Unfold Box en
  controleer de samenvatting. Start daarna zelf de zwarte gereedstand.
- **Video kiezen:** meegeleverde video's uit JSON of lokaal geïmporteerde MP4-bestanden.
  De meegeleverde lijst is standaard leeg. Eigen video's kunnen worden hernoemd en verwijderd.
- **Preview:** een kleine videopreview met bediening in de videostap en een
  fullscreen preview van het volledige verhaal vanuit de samenvatting.
- **Schermrichting:** kiezen tussen Staand en Liggend; de oorspronkelijke
  beeldverhouding blijft behouden, met zwarte balken waar nodig.
- **Experience Ending Screen:** na de video verschijnt de persoonlijke afsluiting
  met het gekozen thema, titel en boodschap.
- **Experience-thema:** categorie en variant kiezen, met afbeelding, titel en
  beschrijving. Kleuren en achtergrond veranderen onmiddellijk; de keuze blijft
  bewaard na een herstart. Thema-instellingen zijn tijdens import en gereedstand vergrendeld.
- **Experience-wizard:** gelegenheid, sfeer, video, persoonlijke boodschap en
  opslaan in vijf stappen. Een apparaat of verbinding is niet vereist.
- **Lokale opslag:** de naam, keuzes, schermrichting en persoonlijke boodschap
  blijven per opgeslagen verhaal beschikbaar na een herstart.
- **Welkom:** na het native Android-splashscreen toont Unfold bij iedere nieuwe
  appstart een korte, geanimeerde introductie en opent daarna de bibliotheek.

## Projectindeling

| Locatie | Functie |
|---|---|
| [Views](ChristmasBox/Views) | Welkomstscherm, hoofdscherm, preview, fullscreen video en apparaatselectie |
| [ViewModels](ChristmasBox/ViewModels) | Wizardnavigatie, ervaringstoestand, apparaatkeuze, welkomstscherm en unboxing-flow |
| [Services](ChristmasBox/Services) | BLE, videoregister, import, lokale opslag en thema-engine |
| [Resources/Raw](ChristmasBox/Resources/Raw) | Verpakte video's en `Videos.json` |
| [Resources/Themes](ChristmasBox/Resources/Themes) | Thema-afbeeldingen en vervaagde achtergronden per gelegenheid |
| [Resources/Styles](ChristmasBox/Resources/Styles) | Actieve gedeelde kleuren en controlstijlen |
| [Resources/AppIcon](ChristmasBox/Resources/AppIcon) | Unfold-pictogram voor app-icoon en splashscreen |
| [ChristmasBox.Tests](ChristmasBox.Tests) | Gerichte tests voor BLE, opslag, playbackbediening, thema's en wizardnavigatie |
| [sketch_dec11a.ino](sketch_dec11a.ino) | ESP32-S3-firmware met Hall-sensor en BLE-notificaties |

## Welkomstintro

Bij een nieuwe appstart volgt na het native Android-splashscreen de
[WelcomePage](ChristmasBox/Views/WelcomePage.xaml). Het Unfold-logo verschijnt
met een zachte fade-in en subtiele gouden gloed; daarna vervagen de naam en
tagline achtereenvolgens in beeld. Na een korte pauze vervaagt het welkomsscherm
en navigeert Shell rechtstreeks naar de ervaringsbibliotheek. De introductie wordt
binnen dezelfde appstart niet opnieuw afgespeeld.

De animaties en navigatie staan in
[WelcomePage.xaml.cs](ChristmasBox/Views/WelcomePage.xaml.cs); de merknaam en
tagline komen uit [WelcomeViewModel](ChristmasBox/ViewModels/WelcomeViewModel.cs).
De naam gebruikt Outfit Medium en de tagline Outfit Light; beide lettertypen zijn
lokaal meegeleverd. Hun licentie staat in [Outfit-OFL.txt](ChristmasBox/Resources/Raw/Licenses/Outfit-OFL.txt).
De actie-iconen op de ervaringspagina zijn aangepast van
[Material Symbols](https://github.com/google/material-design-icons) van Google;
hun [Apache-2.0-licentie](ChristmasBox/Resources/Raw/Licenses/material_symbols_apache_2.txt)
wordt meegeleverd.
De introductie duurt bij de huidige instellingen ongeveer 3,7 seconden: logo en
titel faden rustig in, de tagline wordt van links naar rechts onthuld en de pagina
vervaagt daarna naar de bibliotheek. Tik ergens op de welkomstpagina om de animatie
over te slaan en direct naar de bibliotheek te gaan.
De app gebruikt hetzelfde Unfold-pictogram als het launcher-icon. Het native
splashscreen gebruikt dezelfde diepe nachtblauwe achtergrond als de introductie,
voor een rustige overgang. BLE en unboxing-flow blijven ongewijzigd.
De bibliotheek laadt opgeslagen verhalen automatisch bij het openen.

## Mijn verhalen

De [ExperiencesPage](ChristmasBox/Views/ExperiencesPage.xaml) toont kaarten met
naam, gelegenheid, sfeer en thema-afbeelding. Tik op een kaart om de
[detailpagina](ChristmasBox/Views/ExperienceDetailPage.xaml) te openen. Daar zie je
ook de gekozen video, titel en boodschap en kun je het verhaal voorbereiden,
bewerken, dupliceren of verwijderen. **Bewerken** opent de wizard met de opgeslagen
waarden en toont een laadscherm zolang die wordt geopend. **Dupliceren** maakt een
onafhankelijke kopie met `(Kopie)` achter de naam; **Verwijderen** vraagt bevestiging.

Appmeldingen, bevestigingen en invoervragen gebruiken de gedeelde
[UnfoldDialog](ChristmasBox/Controls/UnfoldDialog.xaml). Terug of buiten de
dialoog tikken annuleert de actie. Android-systeemschermen, zoals de
bestandskiezer en permissieverzoeken, blijven van het besturingssysteem.

[ExperienceRepository](ChristmasBox/Services/ExperienceRepository.cs) bewaart de
bibliotheek als JSON in `AppDataDirectory/experiences.json`. Opslaan gebeurt via
een tijdelijk bestand; een onleesbare bibliotheek geeft een foutmelding en wordt
niet overschreven. De opgeslagen
[ExperienceDefinition](ChristmasBox/Models/Library/ExperienceDefinition.cs) is
afzonderlijk van de bestaande afspeelsnapshot met dezelfde naam.
Video's worden niet gekopieerd bij dupliceren. Een eigen video die door een
opgeslagen verhaal wordt gebruikt, kan pas worden verwijderd nadat alle
betrokken verhalen zijn aangepast of verwijderd. Als een opgeslagen video
toch ontbreekt, moet je bij het bewerken een andere video kiezen.
Een eerder in Preferences opgeslagen persoonlijke boodschap wordt niet
automatisch naar een nieuw verhaal overgenomen.

## Experience-wizard

De [MainPage](ChristmasBox/Views/MainPage.xaml) gebruikt
[ExperienceWizardViewModel](ChristmasBox/ViewModels/ExperienceWizardViewModel.cs)
om de setup stap voor stap te begeleiden:

1. **Gelegenheid:** Kerst, Verjaardag of Uitnodiging. Elke kaart toont de afbeelding van de eerste geregistreerde variant van die categorie.
2. **Sfeer:** kies een variant aan de hand van de thema-afbeelding; de achtergrond, kleuren, titel en beschrijving volgen direct het gekozen thema.
3. **Video:** kies een meegeleverde of geïmporteerde video en bekijk het voorbeeld.
   De schermrichting wordt automatisch bepaald, rekening houdend met videorotatie;
   je kunt die daarna handmatig aanpassen. Een vierkante video of onleesbare metadata
   vraagt om een handmatige keuze. Bij het bewerken blijft de opgeslagen richting
   behouden totdat je een andere video kiest. Importeren, hernoemen en verwijderen
   blijven beschikbaar.
4. **Persoonlijke boodschap:** pas de titel en boodschap van het eindscherm aan.
5. **Opslaan:** geef het verhaal een naam, controleer de keuzes en tik op **Opslaan**.
   Het verhaal verschijnt daarna in de bibliotheek.
   De voorbeeldkaart toont de afsluittekst over het thema-artwork in een kader
   met de beeldverhouding van het scherm in de gekozen Portrait/Landscape-stand.
   Naast het kader kan daardoor ruimte zichtbaar zijn. Tik erop voor een
   fullscreen preview die op zijn vroegst na één seconde de video start en
   daarna de eindkaart toont; Unfold gebruikt daar dezelfde oriëntatie. Sluit
   de preview tijdens de video of eindkaart met het kruisje rechtsboven. Na een
   landscape-preview verschijnt de wizard in portrait, ook als je de telefoon
   nog horizontaal houdt. Zodra je de telefoon rechtop draait, wordt de eerdere
   Android-oriëntatie-instelling hersteld.

De wizard voorkomt doorgaan zonder video en opslaan zonder naam. Teruggaan verandert
geen eerder gekozen waarden. Veeg naar links voor de volgende stap of naar rechts
voor de vorige; dezelfde voorwaarden gelden als voor de navigatieknoppen. Veeg
buiten de invoervelden, keuzelijsten en videobediening om die normaal te gebruiken.
De navigatieknoppen hebben gelijke breedte; op de eerste stap staat links
**Annuleren**. **Terug** heeft een transparante achtergrond
met een accentkleurige rand; **Volgende** en **Opslaan** gebruiken de
accentkleur wanneer ze beschikbaar zijn. Een uitgeschakelde primaire knop krijgt
een gedempte stijl zonder schaduw. Op lichte achtergronden kan de transparante
terugknop minder contrast hebben.
Bij een geldige veeg schuift de inhoud naar de volgende of vorige stap.
De kaarten voor gelegenheid en sfeer verschijnen bij het openen van de stap na elkaar.
De Android-terugknop sluit eerst een open voorbeeld en gaat anders naar de vorige
wizardstap. Op de eerste stap kun je na bevestiging terug naar de bibliotheek.
Niet-opgeslagen wijzigingen gaan dan verloren.

## Hardware

| Component | Doel |
|---|---|
| ESP32 | BLE-controller |
| Android-telefoon | Ontvangt BLE-events en toont berichten |
| USB-datakabels | De ESP32 en telefoon aansluiten op de pc |
| A3144 Hall-sensor en magneet | Detecteren wanneer de doos opent of sluit |
| Dupont-draden en USB-powerbank | Sensor aansluiten en ESP32 voeden |

Het bord werd verwacht als een ESP32-C3 Super Mini, maar de uploadtool herkende
de aangesloten chip als **ESP32-S3**. Gebruik voor dit bord daarom de
**ESP32S3 Dev Module** in Arduino IDE. Controleer bij een ander bord de
daadwerkelijke chip en kies het bijbehorende bordtype. De huidige sketch gebruikt
GPIO 2 (`HALL_PIN`) met `INPUT_PULLUP`: HIGH betekent OPEN, LOW betekent CLOSED.
Controleer de pinout en elektrische aansluiting van het bord en de sensor
voordat je deze aansluit.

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

### Huidige sensorsketch en BLE-identificatie

Open [sketch_dec11a.ino](sketch_dec11a.ino) in Arduino IDE en upload hem naar
de ESP32-S3. De sketch controleert de Hall-sensor iedere 50 ms en verstuurt
alleen bij een toestandswijziging een event: `1 = BOX_OPENED`, `2 = BOX_CLOSED`.
Er wordt bij verbinden geen initiële sensorstatus verstuurd; open of sluit
de doos om een nieuw event te genereren.

De huidige BLE-identificatie is:

| Onderdeel | Waarde |
|---|---|
| Apparaatnaam | `ChristmasBox` |
| Service-UUID | `09339724-f7dc-4a1e-a77d-0918459e7a24` |
| Event-characteristic-UUID | `1743902b-4379-4c3b-b221-6b7bb74d76b2` |

Deze UUID's moeten identiek zijn in de firmware en in
[BluetoothService.cs](ChristmasBox/Services/BluetoothService.cs). Een UUID is
een identificatie, geen wachtwoord of beveiliging. Na een UUID-wijziging moet
je zowel de firmware opnieuw uploaden als de bijgewerkte app installeren.

### Tijdelijke BLE-testsketch zonder sensor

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

class ChristmasBoxServerCallbacks : public BLEServerCallbacks {
  void onDisconnect(BLEServer* server) override {
    BLEDevice::startAdvertising();
  }
};

void setup() {
  BLEDevice::init("ChristmasBox");

  BLEServer* server = BLEDevice::createServer();
  server->setCallbacks(new ChristmasBoxServerCallbacks());
  BLEService* service = server->createService(
    "09339724-f7dc-4a1e-a77d-0918459e7a24"
  );

  eventCharacteristic = service->createCharacteristic(
    "1743902b-4379-4c3b-b221-6b7bb74d76b2",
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

Zowel deze testsketch als [sketch_dec11a.ino](sketch_dec11a.ino) starten
BLE-advertising opnieuw bij een disconnect. Zo wordt de ESP32 opnieuw vindbaar
wanneer je de app sluit en later opnieuw een Unfold Box verbindt. Upload de
gewijzigde sketch opnieuw naar de ESP32; een app-update alleen wijzigt de
firmware niet. Test verbinden → app volledig sluiten → opnieuw openen →
verbinden, zonder de ESP32 te resetten.

## 3. App op de Android-telefoon installeren

Gebruik voor de BLE-test een echte Android-telefoon: Android-emulators bieden
doorgaans geen bruikbare BLE-verbinding met de ESP32.
Voor videoweergave is Android 8.0 (API 26) of hoger nodig.

Schakel op de telefoon **Ontwikkelaarsopties** en **USB-foutopsporing** in.
Op de geteste Samsung Galaxy Z Flip6:

1. Open **Instellingen > Info telefoon > Softwaregegevens**.
2. Tik zeven keer op **Buildnummer** en voer zo nodig de pincode in.
3. Open **Instellingen > Ontwikkelaarsopties** en schakel
   **USB-foutopsporing** in.
4. Als de schakelaar grijs is, controleer dan **Beveiliging en privacy >
   Automatische blokkering**. Deze moest op het geteste toestel tijdelijk uit.
   Niet elk Samsung-toestel toont deze optie; sla deze stap over als ze ontbreekt.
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

## 4. Een verhaal maken

1. Open de Unfold-app en tik op **Nieuw verhaal**.
2. Doorloop de wizard: kies de gelegenheid en sfeer, selecteer een video en stel
   de gewenste schermrichting in. De kleine preview start niet automatisch en speelt
   met geluid; het mediavolume van de telefoon bepaalt de luidheid.
3. Voeg desgewenst een persoonlijke titel en boodschap toe. Deze worden
   in het verhaal bewaard.
4. Geef het verhaal een naam en tik op **Opslaan**. Tik later in **Mijn verhalen**
   op de kaart om de detailpagina te openen. Daar staan het thema, de video en de
   eindboodschap, met acties om het verhaal voor te bereiden, te bewerken, te
   dupliceren of na bevestiging te verwijderen.

### Een verhaal voorbereiden

1. Open een opgeslagen verhaal en tik op **Voorbereiden**.
2. Tik op een compatibel apparaat om direct te verbinden. Een groene rand
   rond de apparaatkaart bevestigt de verbinding op stap 1 van 2. Tik daarna
   op **Bekijk samenvatting**.
   Met **Verbinding verbreken** koppel je de box los. **Voorbereiding annuleren**
   verbreekt een eventuele verbinding en brengt je terug naar de bibliotheek
   zonder het verhaal te wijzigen. Als verbreken mislukt, blijf je op de
   apparaatkeuze en zie je de fout.
3. Controleer het overzicht (stap 2 van 2) en tik op **Klaarzetten**.
   Op de zwarte achtergrond verschijnen maximaal tien seconden de teksten
   **Voorbereiding geslaagd** en **Plaats mij in de Unfold Box**, samen met
   drie biepjes. Daarna wordt het scherm gedimd voor de gereedstand. Gaat de
   doos eerder open, dan verdwijnt de bevestiging direct en blijft het scherm
   zwart tijdens de wachttijd. Bij een ontbrekende video kun je
   het verhaal bewerken en een andere video kiezen.
4. OPEN speelt de video af; CLOSE stopt of reset de onthulling. Tik op het zwarte
   scherm of gebruik de sluitknop om de gereedstand te verlaten en terug te keren
   naar de bibliotheek.

**Over de lucht:** de ESP32 stuurt BLE-notificaties met byte `1` voor OPEN en
byte `2` voor CLOSE. De app vertaalt die naar de afspeeltoestand. Er wordt
hierbij geen nieuwe firmware of app geïnstalleerd.

### Apparaatkeuze en herverbinden

De app selecteert niet langer automatisch het eerste apparaat met de naam
`ChristmasBox`. [DeviceSelectionPage](ChristmasBox/Views/DeviceSelectionPage.xaml)
toont compatibele BLE-advertenties met naam, apparaat-ID en indicatieve
signaalsterkte. Apparaten met dezelfde naam blijven afzonderlijk selecteerbaar.
Een naamloos apparaat krijgt een naam op basis van zijn korte ID.

- De service-UUID herkent het protocol, niet het chiptype of de betrouwbaarheid.
  Iedere ESP32 met onze BLE-firmware kan worden gekozen, ongeacht de apparaatnaam.
- Ook bij één resultaat kies je zelf het apparaat. Tik op de kaart om direct
  te verbinden; het zoeken stopt. Bij een fout kun je opnieuw op de kaart tikken.
- Na een succesvolle verbinding klinkt hetzelfde succesgeluid als bij het sluiten
  van de doos en blijft de gekozen apparaatkaart zichtbaar met een groene rand.
- **Stop zoeken**, **Opnieuw zoeken** en **Annuleren** laten je de flow zelf sturen.
- Pas na controle van de service, characteristic en notificaties verschijnt
  de groene rand. Een incompatibel of onbereikbaar apparaat geeft een foutmelding.
- **Andere Unfold Box kiezen** maakt wisselen mogelijk buiten de gereedstand.
  Wanneer je een ander apparaat kiest, wordt de huidige verbinding verbroken.
  Deze knop en **Verbinding verbreken** gebruiken een gele accentachtergrond.
- Bij verbindingsverlies stopt de video of geplande start en verlaat de app
  de gereedstand. Kies opnieuw een apparaat; er wordt nooit automatisch met
  een andere doos verbonden.
- Zoeken en verbinden worden geannuleerd bij sluiten van het selectiescherm
  of achtergrondmodus. De verbindingsstatus wordt bij terugkeer gesynchroniseerd.

Koppelen via de Bluetooth-instellingen van Android is voor deze BLE-flow
niet nodig. Er wordt in deze versie geen gekozen apparaat permanent onthouden.

### Definitief BLE-protocol en videoweergave

- `1 = BOX_OPENED`: als de gereedstand actief is, verdwijnt alle status-UI
  en start de gekozen video na 500 ms vanaf positie 0, met geluid en zonder
  playback controls. Vlak voor het afspelen verhoogt de app het mediavolume
  van de telefoon indien nodig naar minstens 50%; een hoger volume blijft
  ongewijzigd. Bij een oneven aantal volumestappen wordt naar boven afgerond.
  Dit volume blijft na het uitpakken ingesteld. Voorvertoningen passen het
  volume niet aan. Als verhogen niet lukt, wordt de fout gemeld en start de
  onthulling niet. Tijdens de wachttijd blijft het scherm zwart. De app zet de
  schermhelderheid voor deze opening op 80%. Bij sluiten van de doos gaat de
  helderheid opnieuw naar de laagste stand; bij verlaten van de gereedstand wordt
  de vorige vensterinstelling hersteld. De systeeminstelling blijft behouden.
- CLOSE of het verlaten van de gereedstand tijdens die 500 ms annuleert
  de geplande start; een volgende OPEN krijgt opnieuw de volledige wachttijd.
- Herhaalde OPEN-notificaties tijdens dezelfde opening starten de video niet opnieuw.
- `2 = BOX_CLOSED`: de speler stopt en reset naar positie 0. De app keert terug
  naar het zwarte gereedscherm, klaar voor de volgende opening. De gsm geeft
  een kort oplopend succesgeluid, ook bij opnieuw sluiten. Bij **Klaarzetten**
  klinken nog steeds drie korte piepjes. Het mediavolume van de gsm bepaalt
  de hoorbare luidheid van beide signalen.
- Een nieuw bevestigingssignaal vervangt een lopend signaal. Het signaal
  stopt ook bij de start van de video, verlaten van de gereedstand of achtergrondmodus.
- Na de volgende CLOSE → OPEN begint de video opnieuw bij 0.
- Aan het natuurlijke video-einde vervaagt de video in 500 ms naar het thema-eindscherm.
  Er wordt niet automatisch herhaald. Fullscreen, schermrichting en wakker houden
  blijven actief tot CLOSE; CLOSE verbergt ook het eindscherm en reset de speler.
- Tik tijdens de fullscreen video op het beeld om rechtsboven een kruisje
  te tonen. Tik op het kruisje om de video te stoppen en terug te keren naar
  het menu. De gereedstand wordt uitgeschakeld; apparaat, video en schermrichting
  blijven behouden. Bij iedere nieuwe opening begint het kruisje verborgen.
- Bij verlaten van het scherm of achtergrondmodus stopt de video. Een
  afspeelfout wordt gelogd en zichtbaar gemaakt op het statusscherm.

### Meegeleverde en eigen video's

De meegeleverde videokeuzelijst komt uit [Videos.json](ChristmasBox/Resources/Raw/Videos.json).
Deze lijst is standaard leeg: voeg een eigen video toe in de app of bereid als
ontwikkelaar een meegeleverde video voor. De lokale bestanden `Avicii.mp4` en
`Covid-19 Quarantine Party - The Last One.mp4` worden niet verpakt.
Om als ontwikkelaar een video toe te voegen, plaats je het `.mp4`-bestand in
`ChristmasBox/Resources/Raw` en voeg je een invoer toe met een zichtbare `name`
en de exacte `fileName` aan de JSON-array toe, bijvoorbeeld:

```json
{
  "name": "Verjaardagscadeau",
  "fileName": "Verjaardag.mp4"
}
```

De `name` verschijnt in de dropdown; namen en bestandsnamen moeten uniek zijn.
Bouw en installeer de app opnieuw na wijzigingen aan de video's of de JSON.

Gebruikers kunnen zonder nieuwe app-installatie een eigen video toevoegen:

1. Tik op **Eigen video toevoegen** buiten de gereedstand.
2. Kies een MP4-bestand via de Android-bestandskiezer.
3. Geef een unieke naam en bevestig **Video toevoegen**.
4. De app kopieert de video en toont voortgang. Daarna controleert Android
   of het bestand als video kan worden voorbereid, met geldige afmetingen en duur.
5. Pas na succesvolle import verschijnt de video in de lijst en wordt hij geselecteerd.

De video wordt **lokaal geïmporteerd, niet naar internet geüpload**. De originele
video blijft onaangeroerd. MP4 met H.264-video en AAC-audio is aanbevolen;
de extensie alleen garandeert geen ondersteuning op iedere telefoon.

Eigen video's krijgen unieke interne bestandsnamen en een apart register in
`AppDataDirectory/imported-videos/videos.json`; de verpakte JSON wordt niet gewijzigd.
Ze blijven behouden na app-herstart. Verwijderen van de app of wissen van appgegevens
verwijdert ook deze lokale kopieën.

- Tijdens kopiëren of controleren kun je **Toevoegen annuleren** gebruiken.
- Een nieuw geïmporteerde video mag maximaal 250 MB (250.000.000 bytes) groot zijn.
  Bestaande geïmporteerde video's blijven beschikbaar.
- De app controleert beschikbare ruimte en houdt 10 MiB vrije ruimte als reserve.
  Een mislukte of geannuleerde import laat geen videokopie of lijstitem achter.
- **Hernoemen** en **Verwijderen** zijn alleen beschikbaar voor een geselecteerde
  eigen video. Verwijderen vraagt bevestiging en verwijdert niet het bronbestand.
- Een onleesbaar lokaal register wordt als fout gemeld en niet stilzwijgend vervangen.
  De app herstelt onderbroken lokale import-/verwijderoperaties bij het laden.
- Importeren, hernoemen en verwijderen zijn geblokkeerd tijdens de gereedstand
  of een andere lopende gebruikersactie.

Video's en de JSON worden als `MauiAsset` verpakt. De gekozen video wordt vóór
**Klaarzetten** naar de app-opslag gekopieerd (eigen video's staan daar al), omdat
`MediaSource.FromFile` een fysiek bestandspad nodig heeft.
De bron blijft geladen tussen openingen; Android `MediaElement.Stop()` voert
intern ook `SeekTo(0)` uit. Hierdoor is geen asynchrone seek nodig die een
volgend CLOSE/OPEN-event zou kunnen inhalen.

### Preview, geluid en fullscreen bediening

De preview in de videostap is 200 hoogte-eenheden hoog, verschijnt nadat de video
is voorbereid en gebruikt dezelfde video als de unboxing-speler. Beide spelers
gebruiken `AspectFit`, zodat het beeld niet wordt uitgerekt of bijgesneden.

De `PreviewTemplate` en fullscreen `VideoTemplate` worden in
[MainPage.xaml.cs](ChristmasBox/Views/MainPage.xaml.cs) gemaakt met een
C#-object-initializer: `AndroidViewType` is een `init`-property die de huidige
XAML source generator niet kan instellen. Beide gebruiken op Android een
`TextureView`, zodat het videovoorbeeld met de scrollbare wizard meebeweegt.

| Instelling | `PreviewTemplate` | `VideoTemplate` (unboxing) |
|---|---|---|
| `ShouldAutoPlay` | `False` | `False`; starten gebeurt via OPEN of de fullscreen preview |
| `ShouldShowPlaybackControls` | `True` | `False` |
| `ShouldMute` | `False` (met geluid) | `False` (met geluid) |
| `ShouldLoopPlayback` | `False` | `False` |

De labeltekst is **Videovoorbeeld** en de preview-instelling staat op
`ShouldMute = false`. Om alleen de preview te dempen, wijzig je die instelling
in `PreviewTemplate` naar `true`.

De preview wordt gestopt en zijn bron wordt vrijgegeven zodra de gereedstand
of unboxing start. Bij terugkeer naar de videostap wordt hij opnieuw geladen,
zonder automatisch afspelen. Wisselen van video vervangt ook de preview.
De fullscreen preview in de samenvatting start de video na minimaal één seconde,
gevolgd door de eindkaart. Het kruisje is tijdens beide onderdelen zichtbaar
en brengt je terug naar de samenvatting.

De fullscreen speler toont geen standaard afspeelbediening. Een tik op het
beeld onthult de sluitknop rechtsboven tijdens playback of de fade-overgang.
Sluiten stopt de speler, verlaat de gereedstand en herstelt de normale
schermrotatie en systeembalken. De sluitknop is bij de volgende opening weer verborgen.
Op het eindscherm blijft het sluitkruis verborgen totdat je op het scherm tikt;
CLOSE blijft altijd beschikbaar via de doos.

### Experience Ending Screen

In stap **Persoonlijke boodschap** van de wizard kun je de titel en boodschap
aanpassen. Zonder eigen tekst gebruikt Unfold de standaard van de themacategorie:

| Categorie | Titel | Boodschap |
|---|---|---|
| Kerst | Vrolijk kerstfeest | Ik wens je warme momenten en mooie herinneringen. |
| Verjaardag | Gefeliciteerd | Geniet van je bijzondere dag en vier elk moment. |
| Uitnodiging | Je bent uitgenodigd | We kijken ernaar uit je te verwelkomen. |

Standaardteksten volgen een categoriewissel; zelf geschreven tekst blijft behouden.
Beide velden worden per ervaring in de bibliotheek bewaard. Een leeg veld gebruikt
de themastandaard in het fullscreen voorbeeld.
Voor de bestaande afspeellogica maakt [ThemeManager](ChristmasBox/Services/ThemeManager.cs)
een [ExperienceDefinition](ChristmasBox/Models/ExperienceDefinition.cs) met de
videonaam, themadefinitie en uiteindelijke teksten. De instellingen blijven
vergrendeld gedurende de hele opening, inclusief het eindscherm.

De toestandsmachine in [MainViewModel](ChristmasBox/ViewModels/MainViewModel.cs):

```text
Ready (Waiting + IsReadyForBoxing)
  -> OPEN -> Starting (500 ms) -> Playing
  -> natuurlijk MediaEnded -> FadingToEnding (500 ms) -> ShowingEnding
  -> CLOSE -> Ready
```

[EndingScreenView](ChristmasBox/Views/EndingScreenView.xaml) gebruikt de gedeelde
`ThemeBackgroundImage`, `OverlayColor`, `TextPrimaryColor`, `TextSecondaryColor`
voor artwork, overlay en tekst. De persoonlijke titel en boodschap staan
horizontaal gecentreerd, iets boven het midden; de themanaam wordt niet getoond.
Er is geen bediening
nodig om de ervaring te bekijken; tik op het scherm om het sluitkruis rechtsboven
te tonen en de gereedstand te verlaten. Bij een voorbereide ervaring keer je
terug naar de bibliotheek. Tekst loopt binnen de beschikbare breedte door op
meerdere regels; bij uitzonderlijk lange teksten is scrollen mogelijk.
De gekozen afspeelrichting bepaalt de uitsnede op het eindscherm en in de preview:
in portrait begint de achtergrond links; in landscape blijft de uitsnede gecentreerd.
De afbeeldingsuitsnede wordt berekend op basis van de werkelijke artworkafmetingen.

Het eindscherm wordt tijdens de fade achter de laatste videoframe geplaatst.
[MainPage](ChristmasBox/Views/MainPage.xaml.cs) vervaagt de video met
`FadeToAsync` en gebruikt alleen voor de fullscreen speler Android `TextureView`,
omdat de standaard `SurfaceView` geen betrouwbare transparantie ondersteunt.
Decoder, bronselectie, geluid en `AspectFit` blijven verder ongewijzigd.

Alleen het natuurlijke einde van de actieve fullscreen speler start deze overgang.
De fullscreen preview in de samenvatting gebruikt dezelfde overgang naar de
voorbeeld-eindkaart, zonder de gereedstand te activeren; de kleine videopreview
doet dat niet. CLOSE, de sluitknop, een afspeelfout,
achtergrondmodus of verlaten van de pagina annuleren een eventuele fade. Een
versienummer per opening voorkomt dat een oude fade later een nieuw eindscherm
activeert. Herhaalde OPEN-events tijdens fade of eindscherm worden genegeerd.
Het eindscherm blijft fullscreen en houdt het scherm wakker tot CLOSE. Na CLOSE
stopt en reset de speler naar 0, verschijnen het zwarte gereedscherm en een kort
succesgeluid. Bij fouten of verlaten van de gereedstand verschijnt het menu in
plaats van een eindscherm.

[BluetoothService](ChristmasBox/Services/BluetoothService.cs) beheert discovery,
verbinden en protocol-events. [MainViewModel](ChristmasBox/ViewModels/MainViewModel.cs) verwerkt
die op de main thread en beheert de toestand.
[MainPage](ChristmasBox/Views/MainPage.xaml.cs) bestuurt de `MediaElement`.
[MainActivity](ChristmasBox/Platforms/Android/MainActivity.cs) verbergt tijdens
videomodus de Android-systeembalken en gebruikt `WindowManagerFlags.KeepScreenOn`.
De navigatiebalk is verborgen. Vanaf **Klaarzetten** wordt de gekozen
schermrichting vastgezet, ook tussen openingen. Bij verlaten van de gereedstand
wordt de oorspronkelijke schermoriëntatie hersteld. De video gebruikt
`AspectFit`: de oorspronkelijke beeldverhouding blijft behouden, zonder
vervorming of bijsnijden, met zwarte balken waar nodig.

Het app-pictogram en splashscreen gebruiken hetzelfde
[Unfold-pictogram](ChristmasBox/Resources/AppIcon/unfold_icon.svg). Het app-pictogram
heeft een donkergroene achtergrond (`#123524`); het native splashscreen gebruikt
nachtblauw (`#0B132B`). Na een wijziging moet je de app opnieuw installeren.
Blijft de launcher het oude pictogram tonen, herstart dan de telefoon.

NuGet: `CommunityToolkit.Maui` 14.0.1, `CommunityToolkit.Maui.MediaElement` 8.0.1,
en de bestaande `CommunityToolkit.Mvvm` 8.4.2.
Achtergrondweergave en een media-foreground-service zijn niet ingeschakeld.
De bestaande minimumversie API 21 blijft behouden. Op Android 5–7 blijft BLE
beschikbaar, maar preview en unboxing-video vereisen Android 8.0 of hoger.
De MediaElement-handler en spelers worden alleen vanaf API 26 aangemaakt.

### Experience Theme-engine

In de wizard kies je eerst de gelegenheid en daarna de variant. Thema-afbeeldingen,
titel en beschrijving staan op de keuzeopties. De achtergrond en controlkleuren
veranderen direct, zonder een video te starten of BLE opnieuw te verbinden.
In de eerste twee stappen staat een afzonderlijk met een Gaussische vervaging van
25 bronpixels bewerkte versie van de thema-afbeelding achter een zwarte laag
(70% dekking). De kaarten behouden het originele artwork met een zwarte laag
van 45% en een subtiele schaduw. In de overige stappen houdt een themakleurige
laag (55% dekking) het artwork zichtbaar. Tekst en bediening
staan op donkere, deels transparante panelen (`MenuSurfaceColor`, 82% dekking),
zodat de achtergrond ook achter de panelen zichtbaar blijft zonder de tekst te dimmen.
De achtergrond vult het scherm met `AspectFill`: in portrait wordt het artwork
links uitgelijnd, in landscape gecentreerd. De randen kunnen worden bijgesneden.
Bij een categorie zonder de huidige variant kiest Unfold de eerste beschikbare
variant. Een gedeelde variant zoals Luxury blijft behouden.

[Resources/Themes](ChristmasBox/Resources/Themes) bevat de negen geregistreerde PNG-afbeeldingen:

| Gelegenheid | Map | Bestanden |
|---|---|---|
| Birthday | [Birthday](ChristmasBox/Resources/Themes/Birthday) | `01_birthday_celebration.png`, `02_birthday_party.png`, `03_birthday_luxury.png` |
| Christmas | [Christmas](ChristmasBox/Resources/Themes/Christmas) | `01_christmas_cozy.png`, `02_christmas_magic.png`, `03_christmas_luxury.png` |
| Invitation | [Invitation](ChristmasBox/Resources/Themes/Invitation) | `01_invitation_concert.png`, `02_invitation_gala.png`, `03_invitation_premium.png` |

Het bestaande Invitation Luxury-artwork (een theaterzaal) is hergebruikt als
Concert. De andere afbeeldingen zijn alleen waar nodig hernoemd; er is geen nieuw artwork gegenereerd.
[ChristmasBox.csproj](ChristmasBox/ChristmasBox.csproj) registreert de PNG's met
`MauiImage` en een `Link`-alias: bijvoorbeeld
`theme_01_birthday_celebration.png`. Zo blijven de gevraagde genummerde
bronbestanden bestaan, terwijl Android-resourcenamen met een letter beginnen.

Voor elk thema staat in [Blurred](ChristmasBox/Resources/Themes/Blurred) een
afzonderlijke achtergrond met dezelfde naam en het achtervoegsel `_blurred`.
Voeg bij een nieuw thema ook zo'n bestand toe; de originele afbeelding blijft
voor de kaarten behouden. De huidige achtergronden zijn gemaakt met FFmpeg
en een Gaussische vervaging van 25 pixels op de bronafbeelding, bijvoorbeeld:

```powershell
ffmpeg -i .\ChristmasBox\Resources\Themes\Christmas\01_christmas_cozy.png -vf "gblur=sigma=25:steps=6" -frames:v 1 -update 1 .\ChristmasBox\Resources\Themes\Blurred\Christmas\01_christmas_cozy_blurred.png
```

FFmpeg is alleen nodig om deze bestanden te maken, niet om de app te gebruiken.
De zichtbare vervaging schaalt mee wanneer de achtergrond wordt vergroot.

De architectuur:

- [ThemeCategory](ChristmasBox/Models/ThemeCategory.cs) bevat ook Wedding, Travel,
  Graduation, Sports en BabyShower. Deze verschijnen pas in de UI zodra er
  definities en assets voor zijn geregistreerd.
- [ThemeVariant](ChristmasBox/Models/ThemeVariant.cs) bevat de varianten.
- [IThemeDefinition](ChristmasBox/Models/IThemeDefinition.cs) en
  [ThemeDefinition](ChristmasBox/Models/ThemeDefinition.cs) beschrijven de
  categorie, variant, titel, beschrijving, afbeelding en zeven paletkleuren.
- [ThemeRegistry](ChristmasBox/Services/ThemeRegistry.cs) is de bron voor de negen
  geldige combinaties en de opgegeven kleurpaletten. Nieuwe thema's voeg je hier toe.
- [ThemeManager](ChristmasBox/Services/ThemeManager.cs) is een singleton. Het
  materialiseert het gekozen palet als een ResourceDictionary met
  `PrimaryColor`, `SecondaryColor`, `AccentColor`, `HighlightColor`,
  `TextPrimaryColor`, `TextSecondaryColor`, `OverlayColor`, `MenuSurfaceColor`,
  `ThemeBackgroundImage` en `ThemeBlurredBackgroundImage`. De paneelkleur wordt
  afgeleid van `OverlayColor`; de naam van de vervaagde achtergrond wordt afgeleid
  van de oorspronkelijke bestandsnaam.
  Het werkt dezelfde dictionary bij in plaats van dictionaries op te stapelen.
  De definitie blijft de enige bron voor paletten; afzonderlijke XAML-paletten
  zouden deze gegevens onnodig dupliceren.
- [App.xaml](ChristmasBox/App.xaml) laadt gedeelde resources; de
  [App-constructor](ChristmasBox/App.xaml.cs) koppelt het herstelde thema vóór
  het eerste scherm. [Styles.xaml](ChristmasBox/Resources/Styles/Styles.xaml) en
  [MainPage.xaml](ChristmasBox/Views/MainPage.xaml) gebruiken `DynamicResource`.
  Ook het apparaatselectiescherm volgt het experience-thema.
- [ExperienceColors.xaml](ChristmasBox/Resources/Styles/ExperienceColors.xaml)
  bevat vaste semantische kleuren voor playback, transparantie, de sluitknop
  en verbindingsstatus. Sommige views leggen daarnaast specifieke
  weergavekleuren en overlays vast.

De keuze wordt opgeslagen in MAUI `Preferences` onder `unfold.experienceTheme`,
met een stabiele ID zoals `Birthday.Party`. Zonder bestaande keuze is
**Kerst - Gezellig** de compatibele standaard. Een niet meer beschikbare opgeslagen
ID wordt met een waarschuwing in de logging vervangen door deze standaard.
Onbekende categorie/variant-combinaties worden geweigerd, niet stilzwijgend toegepast.

De bestaande video-dropdown, import, preview met geluid en unboxing-cyclus
blijven behouden. Theme-selectors zijn net als de andere instellingen uitgeschakeld
tijdens een actie of gereedstand. De gereedstand heeft een zwarte achtergrond;
ook eventuele balken rond fullscreen video blijven zwart, onafhankelijk van het thema.

### Migratie van ChristmasBox naar Unfold

1. Installeer Unfold als **update**, met dezelfde signing key. De zichtbare appnaam
   en schermtitels zijn Unfold; de versie is 1.1 met Android-versioncode 2.
   Voor volgende releases moet de versioncode hoger zijn dan die van de geïnstalleerde versie.
2. De Android-app-ID blijft `com.companyname.christmasbox`. Wijzig die niet:
   Android zou dan een andere app installeren met een nieuwe datasandbox.
   Verwijder de oude installatie niet en wis de appgegevens niet.
3. De interne namespace, projectnaam en mappen blijven `ChristmasBox`. Dat zijn
   geen gebruikersbranding; een brede technische rename is niet nodig voor de migratie.
4. De lokale catalogus en mappen `imported-videos` en `packaged-videos` blijven
   ongewijzigd. Een in-place update behoudt eigen video's; er is geen bestandscopy-migratie nodig.
5. De firmware mag nog steeds `ChristmasBox` adverteren. De service-UUID,
   characteristic-UUID en bytes `1 = OPEN`, `2 = CLOSE` zijn ongewijzigd.
   Een hardware-advertisingnaam kan daardoor nog zichtbaar zijn in de apparatenlijst.
6. De nieuwe themakeuze gebruikt een nieuwe Preferences-key, zonder andere
   appgegevens te veranderen. Het app-pictogram en splashscreen gebruiken het
   Unfold-artwork. De Android-icoonverwijzingen zijn `@mipmap/unfold_icon` en
   `@mipmap/unfold_icon_round`, passend bij het geregistreerde SVG-bestand.

Controleer een upgrade op een echte telefoon met een reeds geïmporteerde video:
installeer de update, controleer de catalogus, kies een thema, herstart de app en
test dezelfde ESP32 en OPEN/CLOSE-cyclus.

Controleer op een echte telefoon: CLOSE → OPEN → herhaalde OPEN → CLOSE →
OPEN, inclusief een snelle OPEN/CLOSE tijdens het voorbereiden van de video.
Test dit zowel met **Portrait** als **Landscape** en controleer dat de video
volledig zichtbaar is zonder uitrekken of bijsnijden. Controleer dat de
gekozen richting behouden blijft na CLOSE en de normale schermrotatie
terugkomt wanneer je op het zwarte gereedscherm tikt.
Controleer positie 0 bij iedere nieuwe opening, onmiddellijk stoppen, geluid,
fullscreen en geen dimmen tijdens playback. Na CLOSE blijven de systeembalken
verborgen in de gereedstand; ze keren terug bij verlaten van die stand.
Controleer de drie biepjes bij **Klaarzetten** en het succesgeluid bij iedere sluiting.
Controleer de kleine preview met geluid, wisselen van video en het stoppen van de preview
bij **Klaarzetten**. Test fullscreen tik → kruisje → menu tijdens playback
en tijdens de fade; hierbij mag geen eindscherm verschijnen.
Laat een video natuurlijk eindigen en controleer de fade en het eindscherm.
Controleer dat het sluitkruis eerst verborgen is, verschijnt na een tik en
terugkeert naar de bibliotheek wanneer je erop tikt.
Sluit vervolgens de doos: het eindscherm moet verdwijnen en de volgende OPEN
moet opnieuw bij videopositie 0 beginnen.
De tijdelijke testsketch hierboven verstuurt alleen OPEN en test dus geen CLOSE.

### Automatische tests en hardwarecontrole

Voer vanuit de repositorymap de gerichte xUnit-tests uit:

```powershell
dotnet test .\ChristmasBox.Tests\ChristmasBox.Tests.csproj
dotnet build .\ChristmasBox\ChristmasBox.csproj -f net10.0-android
```

De tests linken de platformonafhankelijke opslagcode, BLE-service en hoofd-ViewModel, met
een gemockte BLE-adapter. Ze controleren onder andere expliciete apparaatkeuze,
compatibiliteit, annulering, herverbinden, importpersistentie, rollback bij fouten
en terugkeer naar het menu via de sluitknop. De thematests controleren de actieve
ResourceDictionary, behoud van andere resources, herstel van Preferences,
ongeldige combinaties, verpakte artworkbestanden en categorie/variant-wissels
zonder wijziging van de cadeauconfiguratie. Wizard- en bibliotheektests controleren
videoselectie, terugnavigatie, themawijziging, bewerken, dupliceren en JSON-opslag.
Playbacktests controleren daarnaast het natuurlijke einde, CLOSE tijdens playback,
fade en eindscherm, oude fade-completions na een nieuwe opening, afspeelfouten,
verlaten van de gereedstand, de minimale volumestand en thema-afgeleide of
persoonlijke afsluitteksten.
Ze vervangen geen hardwaretest van BLE, de bestandskiezer, native tikbediening
of de Android-videodecoder.

Controleer de bibliotheek aanvullend op een echte telefoon:

- Maak, bewerk en dupliceer een ervaring; herstart en controleer de opgeslagen gegevens.
- Verwijder een ervaring en controleer dat andere ervaringen en de video behouden blijven.
- Controleer dat een video in gebruik niet kan worden verwijderd.
- Doorloop de vijf wizardstappen zonder apparaatverbinding en controleer de voorbeeldweergave.
- Tik op een ervaringskaart en controleer de details en vier acties op de detailpagina.

Controleer ook de afzonderlijke voorbereidings- en activeringsflow:

- Twee ESP32's tegelijk, ook met dezelfde naam: alleen het aangetikte apparaat verbindt.
- Geen resultaten, geweigerde permissies en ESP32 uitschakelen tijdens verbinden.
- App sluiten/heropenen en herstel na verbindingsverlies.
- Annuleer de voorbereiding met en zonder verbinding; controleer dat een actieve
  verbinding wordt verbroken en een fout zichtbaar blijft als dat niet lukt.
- Eigen MP4 importeren, hernoemen, herstarten en verwijderen.
- Toevoegen annuleren en een onbruikbare video kiezen.
- Controleer dat de meegeleverde video's en het oorspronkelijke importbestand behouden blijven.
- Test alle negen thema's, leesbaarheid en scrollen in Portrait en Landscape.
- Herstart na een themakeuze en controleer dat die keuze is hersteld.
- Ga terug naar eerdere stappen en controleer dat gelegenheid, sfeer, video en boodschap behouden blijven.
- Pas de persoonlijke boodschap aan, herstart de app en controleer dat de tekst is hersteld.
- Tik op de voorbeeldkaart in de samenvatting; controleer de volledige video,
  de startvertraging van minimaal één seconde, de overgang naar de eindkaart,
  de gekozen Portrait-/Landscape-oriëntatie en het kruisje terug naar de
  samenvatting tijdens zowel video als eindkaart. Sluit ook tijdens de wachttijd.
- Sluit een landscape-preview terwijl je de telefoon horizontaal houdt: de wizard moet
  direct portrait tonen. Draai de telefoon rechtop en controleer daarna automatische rotatie.
- Draai de wizard zelf naar landscape en controleer dat de inhoud en knoppen bruikbaar blijven.
- Controleer dat het gereedscherm bij ieder thema zwart blijft en de themakeuze
  na fullscreen tik → kruisje → menu behouden is.
- Controleer de bevestigingstekst op het zwarte scherm en dat ze na tien seconden verdwijnt.
- Controleer bij de onthulling het mediavolume onder en boven 50%, inclusief een
  oneven aantal volumestappen. Controleer ook dat previews het volume niet wijzigen.
- Controleer het eindscherm in Portrait en Landscape met de drie categorieën
  en lange eigen tekst die over meerdere regels loopt; de kleine videopreview
  mag geen eindscherm activeren.
- Test CLOSE, verbindingsverlies en achtergrondmodus vlak voor het video-einde,
  tijdens de fade en tijdens het eindscherm. Er mag geen late overgang optreden.

## Na het testen

Op de geteste Samsung Galaxy Z Flip6:

1. Sluit de Unfold-app. De app blijft op de telefoon geïnstalleerd.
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

- **XA0010: No available device:** controleer met
  `adb devices -l` uit de Android SDK of de telefoon zichtbaar is.
  Een lege lijst betekent dat ADB geen toestel ziet. Gebruik een datakabel,
  ontgrendel de telefoon en zet USB-foutopsporing aan. Dat bestanden zichtbaar
  zijn in Verkenner bewijst alleen dat bestandsoverdracht werkt, niet dat ADB werkt.
  Installeer zo nodig de officiële
  [Samsung USB-driver](https://developer.samsung.com/android-usb-driver).
- **ADB toont `unauthorized`:** accepteer **USB-foutopsporing toestaan** op de
  ontgrendelde telefoon. Verschijnt de melding niet, kies dan bij
  **Opties voor ontwikkelaars > USB-foutopsporingsautorisaties intrekken**
  en sluit de kabel opnieuw aan. Pas bij status `device` kan de app worden geïnstalleerd.
- **Geen herverbinding na sluiten van de app:** upload de huidige sketch met
  `UnfoldServerCallbacks`; deze herstart advertising bij disconnect.
  Controleer ook dat de service- en characteristic-UUID's overeenkomen met de app.
- **Zwart scherm in plaats van video:** controleer dat een video is geselecteerd,
  Bluetooth verbonden is en de gereedstand actief is. Na OPEN blijft het
  scherm nog 500 ms zwart. De zwarte gereedlaag mag tijdens playback niet zichtbaar zijn;
  installeer de huidige app als je nog een oudere versie gebruikt.
- **Biepjes niet hoorbaar:** zet het mediavolume hoger. Het volume wordt pas
  bij het afspelen van de echte onthulling zo nodig verhoogd; de toonsterkte is al maximaal.
- **Preview niet hoorbaar:** de huidige preview heeft geluid ingeschakeld.
  Controleer het mediavolume en of het videobestand een audiotrack bevat.
- **Thema-afbeeldingen niet zichtbaar:** controleer de `MauiImage`-registratie,
  de `theme_`-alias in de registry en of de nieuwste APK is geïnstalleerd.
  De afbeelding is alleen op het menu zichtbaar, niet tijdens gereedstand of video.
  Oudere builds dekten de menuachtergrond vrijwel volledig af met een donkere laag
  en ondoorzichtige panelen; installeer de bijgewerkte build.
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
