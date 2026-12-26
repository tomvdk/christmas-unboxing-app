# Hardware en ESP32

### Hardware (huidige ESP32-variant)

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

Open [sketch_dec11a.ino](../../ESP32-Config/sketch_dec11a.ino) in Arduino IDE en upload hem naar
de ESP32-S3. De sketch controleert de Hall-sensor iedere 50 ms en verstuurt
alleen bij een toestandswijziging een event: `1 = BOX_OPENED`, `2 = BOX_CLOSED`.
Er wordt bij verbinden geen initiële sensorstatus verstuurd; open of sluit
de doos om een nieuw event te genereren.

De BLE-identificatie voor de bestaande ESP32-modus is:

| Onderdeel | Waarde |
|---|---|
| Apparaatnaam | `ChristmasBox` |
| Service-UUID | `09339724-f7dc-4a1e-a77d-0918459e7a24` |
| Event-characteristic-UUID | `1743902b-4379-4c3b-b221-6b7bb74d76b2` |

Deze UUID's moeten identiek zijn in de firmware en in
[BluetoothService.cs](../../ChristmasBox/Services/BluetoothService.cs). Een UUID is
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
afzonderlijk geïnstalleerd volgens de [Android-installatie](../development/ontwikkelomgeving.md).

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
[`BluetoothService`](../../ChristmasBox/Services/BluetoothService.cs) en
[`BoxEventType`](../../ChristmasBox/Models/BoxEventType.cs). Deze testsketch staat
alleen in dit document; bewaar hem desgewenst ook als sketch in Arduino IDE.

Zowel deze testsketch als [sketch_dec11a.ino](../../ESP32-Config/sketch_dec11a.ino) starten
BLE-advertising opnieuw bij een disconnect. Zo wordt de ESP32 opnieuw vindbaar
wanneer je de app sluit en later opnieuw een Unfold Box verbindt. Upload de
gewijzigde sketch opnieuw naar de ESP32; een app-update alleen wijzigt de
firmware niet. Test verbinden → app volledig sluiten → opnieuw openen →
verbinden, zonder de ESP32 te resetten.
