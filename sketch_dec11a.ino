#include <BLEDevice.h>
#include <BLEServer.h>
#include <BLEUtils.h>
#include <BLE2902.h>

BLECharacteristic* eventCharacteristic;

class ChristmasBoxServerCallbacks : public BLEServerCallbacks
{
    void onDisconnect(BLEServer* server) override
    {
        BLEDevice::startAdvertising();
        Serial.println("Verbinding verbroken; ChristmasBox opnieuw vindbaar");
    }
};

#define HALL_PIN 2

bool boxOpened = false;
bool previousState;

void setup()
{
    Serial.begin(115200);

    pinMode(HALL_PIN, INPUT_PULLUP);
    previousState = digitalRead(HALL_PIN);

    BLEDevice::init("ChristmasBox");

    BLEServer* server = BLEDevice::createServer();
    server->setCallbacks(new ChristmasBoxServerCallbacks());

    BLEService* service = server->createService(
        "09339724-f7dc-4a1e-a77d-0918459e7a24"
    );

    eventCharacteristic = service->createCharacteristic(
        "1743902b-4379-4c3b-b221-6b7bb74d76b2",
        BLECharacteristic::PROPERTY_READ |
        BLECharacteristic::PROPERTY_NOTIFY
    );

    eventCharacteristic->addDescriptor(new BLE2902());

    service->start();

    BLEAdvertising* advertising = BLEDevice::getAdvertising();
    advertising->addServiceUUID(service->getUUID());
    advertising->start();

    Serial.println("ChristmasBox Ready");
}

void loop()
{
    bool currentState = digitalRead(HALL_PIN);

    if(currentState != previousState)
    {
        previousState = currentState;

        uint8_t event;

        if(currentState == HIGH)
        {
            event = 1; // OPEN
            Serial.println("BOX OPENED");
        }
        else
        {
            event = 2; // CLOSED
            Serial.println("BOX CLOSED");
        }

        eventCharacteristic->setValue(&event, 1);
        eventCharacteristic->notify();
    }

    delay(50);
}
