# Tests en hardwarevalidatie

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
