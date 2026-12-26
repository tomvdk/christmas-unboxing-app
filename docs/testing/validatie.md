# Tests en hardwarevalidatie

### Automatische tests en hardwarecontrole

Voer vanuit de repositorymap de gerichte xUnit-tests uit:

```powershell
dotnet test .\Unfold.Tests\Unfold.Tests.csproj
dotnet build .\Unfold\Unfold.csproj -f net10.0-android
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
verlaten van de gereedstand en thema-afgeleide of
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
- Controleer dat lagere en hogere uitgangsvolumes naar de afgeronde 70%-stand
  gaan en previews het volume niet wijzigen. Controleer herstel bij CLOSE,
  annulering, verlaten, achtergrondmodus en fouten; tijdens het eindscherm mag
  het volume niet worden hersteld. Pas het volume ook handmatig aan en
  controleer dat die keuze behouden blijft.
- Controleer het eindscherm in Portrait en Landscape met de drie categorieën
  en lange eigen tekst die over meerdere regels loopt; de kleine videopreview
  mag geen eindscherm activeren.
- Test CLOSE, verbindingsverlies en achtergrondmodus vlak voor het video-einde,
  tijdens de fade en tijdens het eindscherm. Er mag geen late overgang optreden.

## Android Debug- en Release-validatie

Unfold ondersteunt Android Debug- en Release-builds.

Voor definitieve hardwarevalidatie gebruiken we een
Release-build. Debug is bedoeld voor ontwikkeling
en diagnostische tests.

### Debug-build

```powershell
dotnet build .\Unfold\Unfold.csproj `
    -f net10.0-android `
    -c Debug
```

Debug kan ontwikkelaarsfunctionaliteit bevatten,
zoals de Camera PoC-testpagina.

Een geslaagde Debug-test vervangt geen Release-validatie.

### Release-build

Genereer een standalone Release-APK:

```powershell
dotnet publish .\Unfold\Unfold.csproj `
    -f net10.0-android `
    -c Release `
    -p:AndroidPackageFormats=apk
```

Dit bouwt de applicatie zonder automatische deployment.

Controleer vóór installatie:

- Correcte ApplicationId.
- Correcte versie en versionCode.
- Geldige en compatibele APK-ondertekening.
- Standalone APK zonder vereiste density-splits.
- Behoud van bestaande applicatiegegevens.

### Veilige installatie

Gebruik voor Release-validatie een gecontroleerde
installatie van de gegenereerde APK.

Belangrijk:

- Gebruik geen automatische uninstall.
- Gebruik geen `adb uninstall` om updatefouten te omzeilen.
- Gebruik geen `adb shell pm clear`.
- Controleer signingcompatibiliteit vóór een update.
- Maak een back-up van onvervangbare gegevens.
- Gebruik `-t:Run` niet voor gecontroleerde
  Release-validatie.

Een bestaande installatie moet waar mogelijk
via een normale Android-update behouden blijven.

### Debug versus Release

| Onderdeel | Debug | Release |
|---|---|---|
| Ontwikkeling en diagnose | Ja | Nee |
| Camera PoC | Beschikbaar indien ingeschakeld | Niet bedoeld voor eindgebruikers |
| Capture the Moment | Ja | Ja |
| Livecamera-preview | Ja | Ja |
| BLE OPEN/CLOSE | Ja | Ja |
| Volume 70% + herstel | Ja | Ja |
| Definitieve hardwarevalidatie | Aanvullend | Vereist |

Controleer dat de Camera PoC-knop niet zichtbaar
is in de Release-gebruikersinterface.

### Hardwarevalidatie na deployment

Voer de definitieve Release-validatie uit op:

- Samsung Galaxy Z Flip6
- Samsung Galaxy Tab A7 SM-T500

Controleer minimaal:

1. App start zonder ActivityNotFoundException.
2. Bestaande Experience Library blijft behouden
   bij een in-place update.
3. Geïmporteerde video's blijven beschikbaar.
4. BLE OPEN/CLOSE werkt.
5. Fullscreen video en geluid werken.
6. Livecamera-preview verschijnt tijdens opname.
7. Rode opname-indicator en Stop werken.
8. Preview blijft zichtbaar tijdens het eindscherm.
9. Opname wordt correct gefinaliseerd.
10. MP4 verschijnt in Samsung Galerij.
11. Volume wordt ingesteld op circa 70%.
12. Oorspronkelijk volume wordt hersteld.
13. Handmatige volumewijzigingen worden gerespecteerd.
14. Snelle CLOSE/OPEN veroorzaakt geen dubbele sessie.

Een geslaagde build of automatische test bewijst
niet dat deployment en native Android-componenten
correct functioneren.

### Bekende deploymentproblemen

**XAIAS0000 - Missing APKs for SCREEN_DENSITY**

Kan ontstaan wanneer de beschikbare APK-splits
niet overeenkomen met de schermdichtheid
van het aangesloten toestel.

Gebruik voor gecontroleerde installatie
een geschikte standalone APK.

**XARUNA7000 - ActivityNotFoundException**

Controleer na project- of namespacewijzigingen
of de geïnstalleerde APK dezelfde MainActivity
registreert als de deployment probeert te starten.

Onderzoek eerst de gegenereerde AndroidManifest
en geïnstalleerde APK.

Verwijder de geïnstalleerde app niet automatisch.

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
