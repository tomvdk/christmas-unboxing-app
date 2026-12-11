#include <BLEDevice.h>
#include <BLEServer.h>
#include <BLEUtils.h>
#include <BLE2902.h>

BLECharacteristic* eventCharacteristic;

void setup() {
  BLEDevice::init("ChristmasBox");

  BLEServer* server = BLEDevice::createServer();
  BLEService* service = server->createService(
    "12345678-1234-1234-1234-1234567890ab"
  );

  eventCharacteristic = service->createCharacteristic(
    "abcdefab-1234-1234-1234-abcdefabcdef",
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