# Unfold

**Every gift has a story.**

Unfold is een Android-app voor het onthullen van persoonlijke verhalen bij
verjaardagen, kerst en uitnodigingen. Je maakt en beheert verhalen in een
lokale bibliotheek. Een wizard helpt je gelegenheid, sfeer, video en persoonlijke
boodschap te kiezen. Een opgeslagen verhaal kan afzonderlijk worden voorbereid
voor een BLE-doos, met de bestaande Bluetooth- en afspeellogica.

## Roadmap: fase 3 — Hardware-Free Unboxing

De bestaande **ESP32 + Hall-sensor** blijft de bewezen automatische startmethode.
In **fase 3 (voorstel)** onderzoeken we drie hardwarevrije alternatieven:

- **Light Trigger:** de ingebouwde lichtsensor detecteert het openen van de doos, indien aanwezig en betrouwbaar.
- **Remote Trigger:** de schenker start of reset het verhaal vanaf een tweede smartphone.
- **Touch Trigger:** de ontvanger start het verhaal rechtstreeks op het afspeeltoestel.

Het doel is minder materiaalkosten en assemblage, met behoud van één gedeelde
Unfold-runtime, Capture the Moment en de huidige BLE-functionaliteit. Er is
**nog geen nieuwe trigger geïmplementeerd of gevalideerd**. Compatibiliteit,
beveiliging en betrouwbaarheid moeten via afzonderlijke PoC's worden bewezen.

**Uitgewerkt voorstel:** [Fase 3 — Hardware-Free Unboxing](docs/roadmap/PHASE_3_HARDWARE_FREE_UNBOXING.md).

## Huidige functionaliteit

- **Capture the Moment:** optionele reactieopname met expliciete toestemming; standaard uit. De Camera PoC is alleen in Debug toegankelijk.
  [Opname, toestemming en preview](docs/architecture/capture-the-moment.md).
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

## Aan de slag

1. [Installeer de ontwikkelomgeving en Android-app](docs/development/ontwikkelomgeving.md).
2. [Configureer de ESP32 en Hall-sensor](docs/hardware/esp32.md).
3. Maak een verhaal, verbind een Unfold Box en zet het verhaal klaar. [Bekijk de volledige werkwijze](docs/architecture/werking.md#4-een-verhaal-maken).

## Documentatie

- [Architectuur en werking](docs/architecture/werking.md)
- [Capture the Moment en Camera PoC](docs/architecture/capture-the-moment.md)
- [Hardware en ESP32](docs/hardware/esp32.md)
- [Ontwikkeling en installatie](docs/development/ontwikkelomgeving.md)
- [Tests en hardwarevalidatie](docs/testing/validatie.md)
- [Problemen oplossen](docs/troubleshooting/problemen.md)
