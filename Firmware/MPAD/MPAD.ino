#include <Wire.h>
#include <Adafruit_MCP23X17.h>
#include <NimBLEDevice.h>
Adafruit_MCP23X17 mcp;
NimBLECharacteristic* events;
NimBLEServer* server;
const uint8_t buttons[]={3,4,5,2,6,7,13,12,8}, a[]={0,15,10}, b[]={1,14,9};
bool raw[9], stable[9]; uint32_t changed[9];
uint8_t prev[3]; int8_t acc[3];
const int8_t q[]={0,-1,1,0,1,0,0,-1,-1,0,0,1,0,1,-1,0};
const int stepsPerClick=4;
bool bitAt(uint16_t v,int p){return (v>>p)&1;}
uint8_t state(uint16_t v,int i){return (bitAt(v,a[i])<<1)|bitAt(v,b[i]);}
class Callbacks: public NimBLEServerCallbacks {
 void onConnect(NimBLEServer* s,NimBLEConnInfo& c) override {s->updateConnParams(c.getConnHandle(),6,12,0,400);}
 void onDisconnect(NimBLEServer*,NimBLEConnInfo&,int) override {NimBLEDevice::startAdvertising();}
};
void emit(uint8_t t,uint8_t i,int8_t v){uint8_t p[]={t,i,(uint8_t)v}; if(server->getConnectedCount()) {events->setValue(p,3);events->notify();}}
void setup(){
 Serial.begin(115200);
 Serial.println("M'PAD : demarrage");
 Wire.begin(16,17); Wire.setClock(400000);
 // Les ponts A0/A1/A2 du module fixent une adresse entre 0x20 et 0x27.
 // Le schema du projet utilise 0x20 ; certains modules sont regles sur 0x27.
 uint8_t mcpAddress=0;
 for(uint8_t address=0x20;address<=0x27;address++){
  Wire.beginTransmission(address);
  if(Wire.endTransmission()==0 && mcp.begin_I2C(address,&Wire)){mcpAddress=address;break;}
 }
 if(!mcpAddress){while(true){Serial.println("MCP23017 introuvable (0x20-0x27) : verifier SDA GPIO16, SCL GPIO17, alimentation et GND. Bluetooth non demarre.");delay(2000);}}
 Serial.print("MCP23017 trouve a 0x");Serial.println(mcpAddress,HEX);
 for(int i=0;i<16;i++)mcp.pinMode(i,INPUT_PULLUP);
 uint16_t g=mcp.readGPIOAB();for(int i=0;i<9;i++){raw[i]=stable[i]=bitAt(g,buttons[i]);changed[i]=millis();}for(int i=0;i<3;i++)prev[i]=state(g,i);
 NimBLEDevice::init("M'PAD");server=NimBLEDevice::createServer();server->setCallbacks(new Callbacks());
 auto svc=server->createService("6e400001-b5a3-f393-e0a9-e50e24dcca9e");events=svc->createCharacteristic("6e400003-b5a3-f393-e0a9-e50e24dcca9e",NIMBLE_PROPERTY::NOTIFY);svc->start();auto adv=NimBLEDevice::getAdvertising();adv->setName("M'PAD");adv->addServiceUUID(svc->getUUID());adv->enableScanResponse(true);
 if(!adv->start()) Serial.println("Echec du demarrage de l'annonce BLE");
}
void loop(){uint16_t g=mcp.readGPIOAB();uint32_t now=millis();
 static uint32_t lastStatus=0;
 if(now-lastStatus>=2000){
  lastStatus=now;
  if(server->getConnectedCount()) Serial.println("M'PAD BLE connecte");
  else if(NimBLEDevice::getAdvertising()->isAdvertising()) Serial.println("M'PAD BLE pret");
  else Serial.println("M'PAD : annonce BLE inactive");
 }
 for(int i=0;i<9;i++){bool r=bitAt(g,buttons[i]);if(r!=raw[i]){raw[i]=r;changed[i]=now;}if(r!=stable[i]&&now-changed[i]>=15){stable[i]=r;emit(1,i+1,!r);}}
 for(int i=0;i<3;i++){uint8_t s=state(g,i);if(s==prev[i])continue;if((s^prev[i])==3)acc[i]=0;else acc[i]+=q[(prev[i]<<2)|s];prev[i]=s;if(acc[i]>=stepsPerClick){acc[i]=0;emit(2,i+1,1);}else if(acc[i]<=-stepsPerClick){acc[i]=0;emit(2,i+1,-1);}}delayMicroseconds(100);}
