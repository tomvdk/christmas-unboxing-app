# Capture the Moment en Camera PoC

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
  ontvanger vooraf is geïnformeerd en mondeling heeft ingestemd met de opname
  en de weergave van het camerabeeld, inclusief geluid indien gekozen. Dit is
  een verklaring van de voorbereider; de app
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

  Het productie-cameravoorbeeld is automatisch beschikbaar bij een goedgekeurde
  reactieopname in Debug en Release. Opname blijft bij iedere voorbereiding
  standaard uit; de bestaande toestemmingsverklaring en permissiecontroles
  blijven vereist. De preview verschijnt pas na
  bevestigde opnamestart, met een rode opnamecirkel linksboven en een vierkante
  stopknop rechtsonder in het beeld. De preview en bediening verdwijnen bij
  stoppen of annuleren; zonder preview blijft de bestaande opname-indicator
  beschikbaar. Een previewfout kan de opname laten stoppen zonder de video te
  onderbreken. De productiepreview is eerder met testvlag als werkend gemeld
  op de Galaxy Z Flip6 en Galaxy Tab A7; deze wijziging moet nog zonder testvlag
  op beide toestellen worden gevalideerd.

  Test op beide doelapparaten ook snelle OPEN/CLOSE, geweigerde toestemming,
  verbroken Bluetooth, afsluiten, achtergrond en een nog lopende finalisatie.
  Controleer daarbij beeld, geluid van het verhaal, indicator en de afspeelbare
  reactie-MP4. Test de productintegratie in Debug en Release op de Galaxy
  Z Flip6 en de Galaxy Tab A7, inclusief beide audiomodi, spraak en de
  aanwezigheid van een geluidsspoor.
