# Unfold — Fase 3: Hardware-Free Unboxing

**Status:** PROPOSED  
**Type:** Productvisie, architectuurvoorstel en ontwikkelroadmap  
**Datum:** 26 december 2026  
**Uitgangspunt:** *Every gift has a story.*

> **Besluit voor deze fase:** onderzoek een hardware-onafhankelijke Unfold-ervaring zonder de bewezen ESP32/BLE-implementatie te verwijderen. Dit document is een voorstel, geen implementatieopdracht.

## 1. Aanleiding

De eerste echte Unfold-onthulling voor Noor toonde de waarde van een persoonlijke herinneringsvideo, een fysieke geschenkdoos en optionele reactieopname. De huidige doos gebruikt een ESP32, Hall-sensor, magneet, voeding en BLE. Dat werkt, maar verhoogt materiaalkost, assemblagetijd, onderhoud en instapdrempel.

**Onderzoeksvraag:** Kan dezelfde ervaring worden gestart met alleen bestaande Android-toestellen en een gewone doos?

## 2. Productdoelen en uitgangspunten

- Extra elektronica is niet noodzakelijk voor de basismodi.
- De bestaande verhalenbibliotheek, video, eindscherm, opname met optioneel geluid, livepreview en galerijpublicatie blijven behouden.
- Eén gedeelde runtime verwerkt start- en stopverzoeken, ongeacht de bron.
- Geen trigger mag de video dubbel starten of onbedoeld opnemen.
- Internet mag niet vereist zijn voor de kernervaring waar dit technisch haalbaar is.
- De bestaande ESP32-modus blijft beschikbaar en regressietests blijven gelden.
- Compatibiliteit en betrouwbaarheid worden op echte toestellen bewezen vóór productievrijgave.

## 3. De vier startmethoden

| Methode | Start | Stop/reset | Extra elektronica in doos | Belangrijkste beperking | Status |
|---|---|---|---|---|---|
| **ESP32 + Hall** | Automatisch bij openen | Automatisch bij sluiten | Ja | Onderdelen, voeding, assemblage | **BEWEZEN** |
| **Light Trigger** | Automatisch bij lichtstijging | Eerst handmatig; lichtdaling onderzoeken | Nee | Omgevingslicht, sensorplaatsing, toestelondersteuning | **PROPOSED** |
| **Remote Trigger** | Schenker drukt Start op tweede smartphone | Stop/reset op remote | Nee | Verbinding, pairing, menselijke timing | **PROPOSED** |
| **Touch Trigger** | Tik op afspeeltoestel | Handmatige stop/reset | Nee | Minder verrassend | **PROPOSED** |

Het tweede toestel voor Remote kan de bestaande smartphone van de schenker zijn. Er is dus geen extra elektronica *in de doos* nodig.

## 4. Light Trigger

### 4.1 Werking

Android biedt `Sensor.TYPE_LIGHT` via `SensorManager` indien het toestel een toegankelijke omgevingslichtsensor heeft. Verifieer op de Galaxy Tab A7 SM-T500 eerst programmatisch of die sensor toegankelijk is; hardwarelijsten alleen zijn onvoldoende bewijs.

1. Kies **Start via lichtsensor** in Klaarzetten.
2. Plaats het toestel zodat de sensor niet door de inlay wordt afgedekt.
3. Sluit de doos en meet een referentiewaarde.
4. Wacht op een stabiele lichtstijging.
5. Stuur één logisch `OPEN`-event naar de gedeelde runtime.
6. Gebruik in de eerste versie een handmatige reset/stop; onderzoek automatische `CLOSE` later.

### 4.2 Detectieontwerp

Gebruik kalibratie, een adaptieve drempel, hysterese, stabilisatietijd en bescherming tegen dubbele events.

**Uitsluitend illustratieve testwaarden:** gesloten 2 lux, OPEN boven 40 lux, CLOSE onder 15 lux. Deze zijn geen gemeten waarden en mogen niet hardcoded als productiecriteria worden overgenomen.

Risico's:
- open doos in donkere ruimte;
- lichtlekken door de verpakking;
- bedekte sensor of hand erboven;
- veranderend schermlicht tijdens afspelen;
- trage of ontbrekende sensorupdates;
- foutieve sluitdetectie door schaduwen.

**Veilige eerste scope:** OPEN-detectie zonder automatische CLOSE. Geen opname of playback stoppen op basis van een onbewezen lichtdaling.

### 4.3 Geïsoleerde PoC

Diagnostisch scherm, los van productie:
- beschikbare sensoren en sensornaam;
- actuele/minimum/maximum lux;
- kalibratie van gesloten doos;
- tijdreeks en gedetecteerde overgangen;
- instelbare drempel en stabilisatieduur;
- exporteerbaar meetlog voor vergelijking.

Voorgestelde acceptatieproef: minimaal 30 openingen in uiteenlopende lichtomstandigheden, geen onbedoelde OPEN bij gesloten doos en als richtdoel detectie binnen 1 seconde. **Dit zijn voorgestelde doelen, geen reeds behaalde prestatiecijfers.**

**GO:** stabiele OPEN-detectie met werkbare inlay. **NO-GO:** te veel foutpositieven, gemiste openingen of sterke afhankelijkheid van verlichting.

## 5. Remote Trigger

### 5.1 Gebruikersscenario

1. Op de tablet staat een verhaal in Ready Mode.
2. De schenker koppelt diens smartphone aan deze voorbereidingssessie.
3. Bij het openen van de doos drukt de schenker op **Start verhaal**.
4. De tablet verwerkt één geautoriseerd OPEN-verzoek.
5. **Stop/reset** kan later op de smartphone worden uitgevoerd.

### 5.2 Transportkeuze

Onderzoek minimaal:
- **Lokaal Wi-Fi:** eenvoudige commando's en status; apparaten moeten elkaar op het netwerk bereiken.
- **BLE:** past bij bestaande BLE-ervaring, maar apparaatrollen en peripheral-ondersteuning moeten onderzocht worden.
- **Wi-Fi Direct/peer-to-peer:** mogelijk zonder router, maar hogere verbindingscomplexiteit.

**Voorstel voor eerste PoC:** lokaal Wi-Fi voor snelle UX-validatie, niet als definitieve transportbeslissing. Een familiefeest zonder internet moet idealiter mogelijk blijven; routervrije werking is afzonderlijk te testen.

### 5.3 Protocolconcept

```json
{
  "version": 1,
  "sessionId": "session-guid",
  "commandId": "command-guid",
  "command": "START"
}
```

Antwoord:

```json
{
  "commandId": "command-guid",
  "status": "ACCEPTED"
}
```

Vereisten:
- expliciete pairing;
- geauthenticeerd kanaal, niet alleen een zichtbare cijfercode;
- unieke sessie- en commando-ID's;
- idempotente verwerking van dubbele START;
- geen commando's uit oude sessies;
- verbindingsstatus en foutmelding;
- remote mag opnameconsent niet omzeilen.

### 5.4 UX

**Unfold Remote:** verbonden toestel, gekozen verhaal, status `Klaar`, grote knop **Start verhaal**, secundair **Stop/reset**. Geen ingewikkelde hardwarediagnostiek in de primaire interface.

Acceptatiedoelen: starten zonder internetverbinding naar een cloud, geen dubbele start na herhaald tikken, veilige stop, duidelijke disconnect en geen ongeautoriseerde bediening.

## 6. Touch Trigger

Een eenvoudige **Tik om jouw verhaal te ontdekken**-actie op het afspeeltoestel. Geen sensor, netwerk of tweede toestel nodig. Dit is de universele fallback, maar vereist interactie van de ontvanger. Opname blijft afzonderlijk opt-in en onderworpen aan dezelfde toestemming en permissies.

## 7. Kosten en assemblage

De hardwarevrije methoden kunnen de variabele kosten voor ESP32, Hall-sensor, magneet, bekabeling, voeding, montage en elektronicatests vermijden. Ze elimineren niet de tablet, geschenkdoos, inlay of softwareontwikkeling.

| Kostencategorie | ESP32/Hall | Light | Remote | Touch |
|---|---|---|---|---|
| Sensorelektronica | Ja | In bestaand toestel | Nee | Nee |
| Bedrading in doos | Ja | Nee | Nee | Nee |
| Aparte ESP32-voeding | Mogelijk | Nee | Nee | Nee |
| Elektronica-assemblage | Ja | Nee | Nee | Nee |
| Toestel-/connectiviteitstest | BLE | Lichtsensor | Pairing/netwerk | UI |
| Nieuwe softwareontwikkeling | Beperkt | Ja | Ja | Ja |

**Kostenformule:** verpakking + inlay + elektronica + assemblage + controle + logistiek + toegerekende softwarekosten.

**Rekenvoorbeeld, niet een offerte:** bij €12 vermeden elektronica- en assemblagekosten per box bedraagt de bruto besparing bij 100 boxen €1.200. Softwareontwikkeling, ondersteuning en compatibiliteit kunnen dit voordeel verkleinen.

Meet later echte BOM-prijzen, montage-uren, uitval, support en retourkosten. Vergelijk ook het herontwerp van een eenvoudigere inlay met meer cadeauvolume.

## 8. Voorgestelde triggerarchitectuur

De werkende playback-engine blijft onafhankelijk van de triggerbron.

```text
ESP32 BLE -----------+
Lichtsensor ---------+
Smartphone Remote ---+--> Trigger Coordinator --> bestaande Unfold-runtime
Touch ---------------+                                 |
                                                       +--> video/eindscherm
                                                       +--> Capture the Moment
                                                       +--> galerij/reset
```

**Conceptueel contract (nog niet geïmplementeerd):**

```csharp
public enum UnfoldTriggerType { Open, Close }

public sealed record UnfoldTriggerEvent(
    UnfoldTriggerType Type,
    string SourceId,
    DateTimeOffset Timestamp);

public interface IUnfoldTriggerSource
{
    event EventHandler<UnfoldTriggerEvent>? TriggerReceived;
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
```

Mogelijke adapters: `BleBoxTriggerSource`, `LightSensorTriggerSource`, `RemoteTriggerSource`, `TouchTriggerSource`.

**Architectuurvoorwaarden:**
- behoud de bestaande state-machine en playbackvertraging van 500 ms;
- slechts één actieve triggerbron en voorbereidingssessie tegelijk;
- negeer OPEN wanneer al wordt afgespeeld;
- geen opname vóór expliciete activering, toestemmingsverklaring en Android-rechten;
- behandel CLOSE/reset verschillend waar een bron geen fysieke sluiting detecteert;
- geen tweede playback- of CameraX-implementatie;
- asynchrone recording-finalisatie en MediaStore-publicatie blijven behouden;
- bij falende triggerbron blijft een veilige handmatige fallback mogelijk.

## 9. Klaarzetten: ontwerpvoorstel

```text
Mijn verhalen
  -> Verhaal selecteren
  -> Klaarzetten
  -> Startmethode kiezen:
     [Automatisch: lichtsensor]
     [Met mijn smartphone]
     [Automatisch: Unfold Box]
     [Tik op het scherm]
  -> Methode kalibreren/koppelen (indien nodig)
  -> Capture the Moment optioneel instellen
  -> Ready Mode
```

Toon de beschikbare methoden en verklaar waarom iets niet werkt: `Geen toegankelijke lichtsensor`, `Remote niet verbonden`, `Unfold Box niet gekoppeld`. Maak beschikbaarheid afhankelijk van echte runtime-detectie, niet enkel toestelnaam.

## 10. Stop- en opnamebeleid

| Methode | Start | Voorlopige beëindiging |
|---|---|---|
| BLE Box | Fysieke OPEN | Fysieke CLOSE |
| Light | Stabiele lichtstijging | Handmatige stop/reset |
| Remote | Bevestigde START | Remote STOP/reset |
| Touch | Tik | Handmatige stop/reset |

Het Stop-opname-icoon moet altijd uitsluitend de opname stoppen, niet het verhaal. Maak het verschil tussen **Stop opname** en **Stop/reset ervaring** duidelijk. Automatische lichtgebaseerde CLOSE wordt pas toegevoegd na een afzonderlijke PoC.

## 11. Faseroadmap

| Subfase | Titel | Deliverable | Status |
|---|---|---|---|
| **3.1** | Triggerarchitectuur-analyse | Repositoryanalyse, interfaceontwerp, impactmatrix | PROPOSED |
| **3.2** | Light Sensor PoC | Luxdiagnostiek, kalibratie, GO/NO-GO | PROPOSED |
| **3.3** | Remote Trigger PoC | Pairing, authenticated START/STOP, verbindingsstatus | PROPOSED |
| **3.4** | Gedeelde Trigger Coordinator | BLE-adapter plus goedgekeurde nieuwe bronnen | PROPOSED |
| **3.5** | Klaarzetten UX | Startmethodekeuze en capabilities | PROPOSED |
| **3.6** | Vereenvoudigde Unfold Box | Passieve inlay, BOM, assemblagemeting | PROPOSED |
| **3.7** | End-to-end validatie | Cross-device/trigger regressie en releasebesluit | PROPOSED |

**Naamconventie:** deze Fase 3 hoort bij de *nieuwe hardwarevrije productroadmap*. De eerdere CameraX/Capture the Moment-fasen hadden ook nummers 3.x; houd beide roadmaps in source control duidelijk gescheiden om nummerverwarring te vermijden.

## 12. Teststrategie

Regressie per ondersteunde trigger:
- start in Ready, geen dubbele OPEN;
- normale video, 60%-volume en eindscherm;
- Capture the Moment uit, video-only en audio;
- REC/Stop, livepreview en galerij-MP4;
- stoppen/resetten en opnieuw klaarzetten;
- snel START/STOP/START, annulering, achtergronding;
- sensorverlies of remote-disconnect;
- expliciete toestemming en Android-permissies;
- werkende originele ESP32/BLE-flow.

Meet op echte apparaten waar relevant: opstartlatentie, gemiste triggers, foutpositieven, frameverlies, audioweergave en bruikbaarheid voor niet-technische gebruikers. Tests met mocks bewijzen geen sensorkwaliteit of draadloze betrouwbaarheid.

## 13. Risicoregister

| Risico | Impact | Mitigatie |
|---|---|---|
| Lichtsensor ontbreekt/niet toegankelijk | Hoog voor Light | Runtime-capabilitycheck en fallback |
| Omgevingslicht veroorzaakt valse trigger | Hoog | Kalibratie, hysterese, apparaatproef |
| Inlay bedekt sensor | Hoog | Fysiek plaatsingsonderzoek |
| Remote raakt verbinding kwijt | Middel | Status, reconnect, lokale fallback |
| Onbevoegde remote stuurt START | Hoog | Pairing, authenticatie, sessiegebonden commando's |
| Nieuwe bron breekt bestaande BLE | Hoog | Adapter, legacy-regressie |
| Opname stopt/onbedoeld start | Hoog | State-machine en consentgates behouden |
| Hardwarevrij is op sommige toestellen niet geschikt | Middel | Touch/Remote/ESP32-keuze behouden |
| Complexiteit groeit sneller dan kosten dalen | Middel | Kleine PoC's en BOM/TCO-metingen |

## 14. Open beslissingen

1. Wordt Light Trigger alleen OPEN of uiteindelijk ook CLOSE?
2. Welk Remote-transport is bruikbaar zonder router of internet?
3. Welke minimale beveiliging en pairing zijn geschikt voor consumentengebruik?
4. Is automatische preview altijd gekoppeld aan actieve opname?
5. Welke meetbare latentie/foutpercentages gelden voor acceptatie?
6. Welke Android-versies en toestellen worden officieel ondersteund?
7. Wanneer valt de keuze op ESP32 in plaats van een sensorvrije modus?
8. Hoe worden softwareontwikkeling en ondersteuning meegeteld in de stuksprijs?

## 15. Aanbevolen volgende actie

1. **Geen productiecode wijzigen.** Eerst bestaande BLE-, playback- en recording-afhankelijkheden analyseren.
2. Een **geïsoleerde Light Sensor PoC** op de Tab A7 uitvoeren met echte luxmetingen in de huidige doos.
3. Parallel de **Remote Trigger UX en transportkeuze** analyseren.
4. Pas na de PoC-resultaten de gedeelde triggerarchitectuur implementeren.
5. De oorspronkelijke ESP32-implementatie behoudt zijn plaats als bewezen automatische methode.

## 16. Succesdefinitie

Fase 3 is geslaagd wanneer ten minste één hardwarevrije startmethode de bestaande volledige Unfold-ervaring betrouwbaar kan activeren, zonder verplichte extra elektronica in de doos, en de oorspronkelijke ESP32-ervaring ongewijzigd blijft werken.

**Productrichting:** Unfold wordt software die van bestaande apparaten een persoonlijke cadeau-ervaring maakt. De slimme doos is een optie, niet de voorwaarde.

*Create the story. Prepare the moment. Unfold the surprise. Capture the memory.*
