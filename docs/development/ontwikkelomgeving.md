# Ontwikkeling en installatie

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
De [tijdelijke testsketch](../hardware/esp32.md#tijdelijke-ble-testsketch-zonder-sensor) verstuurt alleen OPEN en test dus geen CLOSE.
