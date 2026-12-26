# Problemen oplossen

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
  bij het afspelen van de echte onthulling op ongeveer 70% ingesteld; de toonsterkte is al maximaal.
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
