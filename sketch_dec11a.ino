#include <BLEDevice.h>
#include <BLEServer.h>
#include <BLEUtils.h>
#include <BLE2902.h>

BLECharacteristic* eventCharacteristic;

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

    BLEService* service = server->createService(
        "12345678-1234-1234-1234-1234567890ab"
    );

    eventCharacteristic = service->createCharacteristic(
        "abcdefab-1234-1234-1234-abcdefabcdef",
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
