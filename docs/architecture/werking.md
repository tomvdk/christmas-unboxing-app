# Architectuur en werking

## Projectindeling

| Locatie | Functie |
|---|---|
| [Views](../../ChristmasBox/Views) | Welkomstscherm, hoofdscherm, preview, fullscreen video en apparaatselectie |
| [ViewModels](../../ChristmasBox/ViewModels) | Wizardnavigatie, ervaringstoestand, apparaatkeuze, welkomstscherm en unboxing-flow |
| [Services](../../ChristmasBox/Services) | BLE, videoregister, import, lokale opslag en thema-engine |
| [Resources/Raw](../../ChristmasBox/Resources/Raw) | Verpakte video's en `Videos.json` |
| [Resources/Themes](../../ChristmasBox/Resources/Themes) | Thema-afbeeldingen en vervaagde achtergronden per gelegenheid |
| [Resources/Styles](../../ChristmasBox/Resources/Styles) | Actieve gedeelde kleuren en controlstijlen |
| [Resources/AppIcon](../../ChristmasBox/Resources/AppIcon) | Unfold-pictogram voor app-icoon en splashscreen |
| [ChristmasBox.Tests](../../ChristmasBox.Tests) | Gerichte tests voor BLE, opslag, playbackbediening, thema's en wizardnavigatie |
| [sketch_dec11a.ino](../../ESP32-Config/sketch_dec11a.ino) | ESP32-S3-firmware met Hall-sensor en BLE-notificaties |

## Welkomstintro

Bij een nieuwe appstart volgt na het native Android-splashscreen de
[WelcomePage](../../ChristmasBox/Views/WelcomePage.xaml). Het Unfold-logo verschijnt
met een zachte fade-in en subtiele gouden gloed; daarna vervagen de naam en
tagline achtereenvolgens in beeld. Na een korte pauze vervaagt het welkomsscherm
en navigeert Shell rechtstreeks naar de ervaringsbibliotheek. De introductie wordt
binnen dezelfde appstart niet opnieuw afgespeeld.

De animaties en navigatie staan in
[WelcomePage.xaml.cs](../../ChristmasBox/Views/WelcomePage.xaml.cs); de merknaam en
tagline komen uit [WelcomeViewModel](../../ChristmasBox/ViewModels/WelcomeViewModel.cs).
De naam gebruikt Outfit Medium en de tagline Outfit Light; beide lettertypen zijn
lokaal meegeleverd. Hun licentie staat in [Outfit-OFL.txt](../../ChristmasBox/Resources/Raw/Licenses/Outfit-OFL.txt).
De actie-iconen op de ervaringspagina zijn aangepast van
[Material Symbols](https://github.com/google/material-design-icons) van Google;
hun [Apache-2.0-licentie](../../ChristmasBox/Resources/Raw/Licenses/material_symbols_apache_2.txt)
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

De [ExperiencesPage](../../ChristmasBox/Views/ExperiencesPage.xaml) toont kaarten met
naam, gelegenheid, sfeer en thema-afbeelding. Tik op een kaart om de
[detailpagina](../../ChristmasBox/Views/ExperienceDetailPage.xaml) te openen. Daar zie je
ook de gekozen video, titel en boodschap en kun je het verhaal voorbereiden,
bewerken, dupliceren of verwijderen. **Bewerken** opent de wizard met de opgeslagen
waarden en toont een laadscherm zolang die wordt geopend. **Dupliceren** maakt een
onafhankelijke kopie met `(Kopie)` achter de naam; **Verwijderen** vraagt bevestiging.

Appmeldingen, bevestigingen en invoervragen gebruiken de gedeelde
[UnfoldDialog](../../ChristmasBox/Controls/UnfoldDialog.xaml). Terug of buiten de
dialoog tikken annuleert de actie. Android-systeemschermen, zoals de
bestandskiezer en permissieverzoeken, blijven van het besturingssysteem.

[ExperienceRepository](../../ChristmasBox/Services/ExperienceRepository.cs) bewaart de
bibliotheek als JSON in `AppDataDirectory/experiences.json`. Opslaan gebeurt via
een tijdelijk bestand; een onleesbare bibliotheek geeft een foutmelding en wordt
niet overschreven. De opgeslagen
[ExperienceDefinition](../../ChristmasBox/Models/Library/ExperienceDefinition.cs) is
afzonderlijk van de bestaande afspeelsnapshot met dezelfde naam.
Video's worden niet gekopieerd bij dupliceren. Een eigen video die door een
opgeslagen verhaal wordt gebruikt, kan pas worden verwijderd nadat alle
betrokken verhalen zijn aangepast of verwijderd. Als een opgeslagen video
toch ontbreekt, moet je bij het bewerken een andere video kiezen.
Een eerder in Preferences opgeslagen persoonlijke boodschap wordt niet
automatisch naar een nieuw verhaal overgenomen.

## Experience-wizard

De [MainPage](../../ChristmasBox/Views/MainPage.xaml) gebruikt
[ExperienceWizardViewModel](../../ChristmasBox/ViewModels/ExperienceWizardViewModel.cs)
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
`ChristmasBox`. [DeviceSelectionPage](../../ChristmasBox/Views/DeviceSelectionPage.xaml)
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
  playback controls. Vlak voor het afspelen wordt het mediavolume eenmalig
  ingesteld op 70% van de maximale Android-mediastand, naar boven afgerond op
  een beschikbare volumestap en begrensd door het maximum. Dit kan het volume
  verhogen of verlagen; voorvertoningen passen het niet aan. Als instellen niet
  lukt, wordt de fout gemeld en start de onthulling niet.

  Per opening bewaart de app de oorspronkelijke mediastand. Bij CLOSE, annuleren,
  verlaten, achtergrondmodus of beëindiging door een fout wordt deze hersteld,
  mits Unfold het volume heeft gewijzigd en de huidige stand nog gelijk is aan
  de door Unfold ingestelde stand. Een tussentijdse handmatige wijziging blijft
  anders behouden. Een wijziging weg van en terug naar dezelfde stand is niet
  herkenbaar. Herstel gebeurt niet bij de overgang naar het eindscherm. Een
  herstelfout wordt gelogd, zonder de beëindiging te blokkeren of te blijven
  herhalen.

  Tijdens de wachttijd blijft het scherm zwart. De app zet de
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

De meegeleverde videokeuzelijst komt uit [Videos.json](../../ChristmasBox/Resources/Raw/Videos.json).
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
[MainPage.xaml.cs](../../ChristmasBox/Views/MainPage.xaml.cs) gemaakt met een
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
Voor de bestaande afspeellogica maakt [ThemeManager](../../ChristmasBox/Services/ThemeManager.cs)
een [ExperienceDefinition](../../ChristmasBox/Models/ExperienceDefinition.cs) met de
videonaam, themadefinitie en uiteindelijke teksten. De instellingen blijven
vergrendeld gedurende de hele opening, inclusief het eindscherm.

De toestandsmachine in [MainViewModel](../../ChristmasBox/ViewModels/MainViewModel.cs):

```text
Ready (Waiting + IsReadyForBoxing)
  -> OPEN -> Starting (500 ms) -> Playing
  -> natuurlijk MediaEnded -> FadingToEnding (500 ms) -> ShowingEnding
  -> CLOSE -> Ready
```

[EndingScreenView](../../ChristmasBox/Views/EndingScreenView.xaml) gebruikt de gedeelde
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
[MainPage](../../ChristmasBox/Views/MainPage.xaml.cs) vervaagt de video met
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

[BluetoothService](../../ChristmasBox/Services/BluetoothService.cs) beheert discovery,
verbinden en protocol-events. [MainViewModel](../../ChristmasBox/ViewModels/MainViewModel.cs) verwerkt
die op de main thread en beheert de toestand.
[MainPage](../../ChristmasBox/Views/MainPage.xaml.cs) bestuurt de `MediaElement`.
[MainActivity](../../ChristmasBox/Platforms/Android/MainActivity.cs) verbergt tijdens
videomodus de Android-systeembalken en gebruikt `WindowManagerFlags.KeepScreenOn`.
De navigatiebalk is verborgen. Vanaf **Klaarzetten** wordt de gekozen
schermrichting vastgezet, ook tussen openingen. Bij verlaten van de gereedstand
wordt de oorspronkelijke schermoriëntatie hersteld. De video gebruikt
`AspectFit`: de oorspronkelijke beeldverhouding blijft behouden, zonder
vervorming of bijsnijden, met zwarte balken waar nodig.

Het app-pictogram en splashscreen gebruiken hetzelfde
[Unfold-pictogram](../../ChristmasBox/Resources/AppIcon/unfold_icon.svg). Het app-pictogram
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

[Resources/Themes](../../ChristmasBox/Resources/Themes) bevat de negen geregistreerde PNG-afbeeldingen:

| Gelegenheid | Map | Bestanden |
|---|---|---|
| Birthday | [Birthday](../../ChristmasBox/Resources/Themes/Birthday) | `01_birthday_celebration.png`, `02_birthday_party.png`, `03_birthday_luxury.png` |
| Christmas | [Christmas](../../ChristmasBox/Resources/Themes/Christmas) | `01_christmas_cozy.png`, `02_christmas_magic.png`, `03_christmas_luxury.png` |
| Invitation | [Invitation](../../ChristmasBox/Resources/Themes/Invitation) | `01_invitation_concert.png`, `02_invitation_gala.png`, `03_invitation_premium.png` |

Het bestaande Invitation Luxury-artwork (een theaterzaal) is hergebruikt als
Concert. De andere afbeeldingen zijn alleen waar nodig hernoemd; er is geen nieuw artwork gegenereerd.
[ChristmasBox.csproj](../../ChristmasBox/ChristmasBox.csproj) registreert de PNG's met
`MauiImage` en een `Link`-alias: bijvoorbeeld
`theme_01_birthday_celebration.png`. Zo blijven de gevraagde genummerde
bronbestanden bestaan, terwijl Android-resourcenamen met een letter beginnen.

Voor elk thema staat in [Blurred](../../ChristmasBox/Resources/Themes/Blurred) een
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

- [ThemeCategory](../../ChristmasBox/Models/ThemeCategory.cs) bevat ook Wedding, Travel,
  Graduation, Sports en BabyShower. Deze verschijnen pas in de UI zodra er
  definities en assets voor zijn geregistreerd.
- [ThemeVariant](../../ChristmasBox/Models/ThemeVariant.cs) bevat de varianten.
- [IThemeDefinition](../../ChristmasBox/Models/IThemeDefinition.cs) en
  [ThemeDefinition](../../ChristmasBox/Models/ThemeDefinition.cs) beschrijven de
  categorie, variant, titel, beschrijving, afbeelding en zeven paletkleuren.
- [ThemeRegistry](../../ChristmasBox/Services/ThemeRegistry.cs) is de bron voor de negen
  geldige combinaties en de opgegeven kleurpaletten. Nieuwe thema's voeg je hier toe.
- [ThemeManager](../../ChristmasBox/Services/ThemeManager.cs) is een singleton. Het
  materialiseert het gekozen palet als een ResourceDictionary met
  `PrimaryColor`, `SecondaryColor`, `AccentColor`, `HighlightColor`,
  `TextPrimaryColor`, `TextSecondaryColor`, `OverlayColor`, `MenuSurfaceColor`,
  `ThemeBackgroundImage` en `ThemeBlurredBackgroundImage`. De paneelkleur wordt
  afgeleid van `OverlayColor`; de naam van de vervaagde achtergrond wordt afgeleid
  van de oorspronkelijke bestandsnaam.
  Het werkt dezelfde dictionary bij in plaats van dictionaries op te stapelen.
  De definitie blijft de enige bron voor paletten; afzonderlijke XAML-paletten
  zouden deze gegevens onnodig dupliceren.
- [App.xaml](../../ChristmasBox/App.xaml) laadt gedeelde resources; de
  [App-constructor](../../ChristmasBox/App.xaml.cs) koppelt het herstelde thema vóór
  het eerste scherm. [Styles.xaml](../../ChristmasBox/Resources/Styles/Styles.xaml) en
  [MainPage.xaml](../../ChristmasBox/Views/MainPage.xaml) gebruiken `DynamicResource`.
  Ook het apparaatselectiescherm volgt het experience-thema.
- [ExperienceColors.xaml](../../ChristmasBox/Resources/Styles/ExperienceColors.xaml)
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
