#include <Wire.h>
#include <Adafruit_MCP23X17.h>
#include <NimBLEDevice.h>
#include "MpadDisplay.h"
#include "MpadTouch.h"
Adafruit_MCP23X17 mcp;
MpadDisplay screen;
MpadTouch touch;
MpadPanelLink panelLink;
MpadLighting lighting;
class PanelReceiver : public NimBLECharacteristicCallbacks {
 void onWrite(NimBLECharacteristic* characteristic, NimBLEConnInfo&) override {
  const auto value=characteristic->getValue();
  panelLink.receive(reinterpret_cast<const uint8_t*>(value.data()),value.size(),millis());
 }
};
NimBLECharacteristic* events;
NimBLEServer* server;
// Cablage du sketch d'origine. Les numeros ci-dessous sont ceux du MCP23017.
const uint8_t buttons[]={3,4,5,2,6,7,13,12,8};
const uint8_t a[]={0,15,10}, b[]={1,14,9};
bool raw[9], stable[9]; uint32_t changed[9];
uint8_t prev[3]; int8_t acc[3];
const int8_t q[]={0,-1,1,0,1,0,0,-1,-1,0,0,1,0,1,-1,0};
const int stepsPerClick=4;
bool bitAt(uint16_t v,int p){return (v>>p)&1;}
bool readButton(uint16_t g,int i){return bitAt(g,buttons[i]);}
uint8_t state(uint16_t v,int i){return (bitAt(v,a[i])<<1)|bitAt(v,b[i]);}
class Callbacks: public NimBLEServerCallbacks {
 void onConnect(NimBLEServer* s,NimBLEConnInfo& c) override {panelLink.reset();s->updateConnParams(c.getConnHandle(),6,12,0,400);}
 void onDisconnect(NimBLEServer*,NimBLEConnInfo&,int) override {panelLink.reset();NimBLEDevice::startAdvertising();}
};
void emitTouch(uint8_t kind,uint16_t x,uint16_t y) {
 if(!server->getConnectedCount()) return;
 const uint8_t action[]={0xD2,1,kind,uint8_t(x),uint8_t(x>>8),uint8_t(y),uint8_t(y>>8)};
 events->setValue(action,sizeof(action));events->notify();
}
void emit(uint8_t t,uint8_t i,int8_t v){
 if(t==1 && i<=6 && screen.panel.helldiverActive()) {
  uint16_t planet;
  if(v && screen.panel.helldiverButton(i-1,millis(),planet)) emitTouch(12,i-1,planet);
  return;
 }
 uint8_t p[]={t,i,(uint8_t)v};
 if(server->getConnectedCount()) {events->setValue(p,3);events->notify();}
}
void setup(){
 Serial.begin(115200);
 Serial.println("M'PAD : demarrage");
 lighting.begin();
 screen.begin();
 Wire.begin(16,17); Wire.setClock(400000);
 // Les ponts A0/A1/A2 du module fixent une adresse entre 0x20 et 0x27.
 // Le schema du projet utilise 0x20 ; certains modules sont regles sur 0x27.
 uint8_t mcpAddress=0;
 for(uint8_t address=0x20;address<=0x27;address++){
  Wire.beginTransmission(address);
  if(Wire.endTransmission()==0 && mcp.begin_I2C(address,&Wire)){mcpAddress=address;break;}
 }
 if(!mcpAddress){
  screen.showMcpError();
  while(true){Serial.println("MCP23017 introuvable (0x20-0x27) : verifier SDA GPIO16, SCL GPIO17, alimentation et GND. Bluetooth non demarre.");delay(2000);}
 }
 Serial.print("MCP23017 trouve a 0x");Serial.println(mcpAddress,HEX);
 for(uint8_t pin:buttons) mcp.pinMode(pin,INPUT_PULLUP);
 for(int i=0;i<3;i++){mcp.pinMode(a[i],INPUT_PULLUP);mcp.pinMode(b[i],INPUT_PULLUP);}
 screen.mountCard();
 screen.update(millis(),false);
 touch.begin();
 uint16_t g=mcp.readGPIOAB();for(int i=0;i<9;i++){raw[i]=stable[i]=readButton(g,i);changed[i]=millis();}for(int i=0;i<3;i++)prev[i]=state(g,i);
 NimBLEDevice::init("M'PAD");NimBLEDevice::setMTU(247);server=NimBLEDevice::createServer();server->setCallbacks(new Callbacks());
 auto svc=server->createService("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
 events=svc->createCharacteristic("6e400003-b5a3-f393-e0a9-e50e24dcca9e",NIMBLE_PROPERTY::NOTIFY);
 svc->createCharacteristic("6e400002-b5a3-f393-e0a9-e50e24dcca9e",NIMBLE_PROPERTY::WRITE,244)->setCallbacks(new PanelReceiver());
 svc->start();auto adv=NimBLEDevice::getAdvertising();adv->setName("M'PAD");adv->addServiceUUID(svc->getUUID());adv->enableScanResponse(true);
 if(!adv->start()) Serial.println("Echec du demarrage de l'annonce BLE");
}
void loop(){uint16_t g=mcp.readGPIOAB();uint32_t now=millis();
 static uint32_t lastStatus=0;
 static uint32_t lastPanelUs=0;
 if(now-lastStatus>=2000){
  lastStatus=now;
  Serial.printf("RAM libre=%lu minimum=%lu, dernier cycle TFT=%lu us\n",
    (unsigned long)ESP.getFreeHeap(),(unsigned long)ESP.getMinFreeHeap(),(unsigned long)lastPanelUs);
  if(server->getConnectedCount()) Serial.println("M'PAD BLE connecte");
  else if(NimBLEDevice::getAdvertising()->isAdvertising()) Serial.println("M'PAD BLE pret");
  else {
   Serial.println("M'PAD : annonce BLE inactive, nouvelle tentative");
   if(!NimBLEDevice::getAdvertising()->start()) Serial.println("M'PAD : echec de relance BLE");
  }
 }
 for(int i=0;i<9;i++){
  bool r=readButton(g,i);
  if(r!=raw[i]){raw[i]=r;changed[i]=now;}
  if(r!=stable[i]&&now-changed[i]>=15){stable[i]=r;emit(1,i+1,!r);}
 }
 for(int i=0;i<3;i++){uint8_t s=state(g,i);if(s==prev[i])continue;if((s^prev[i])==3)acc[i]=0;else acc[i]+=q[(prev[i]<<2)|s];prev[i]=s;if(acc[i]>=stepsPerClick){acc[i]=0;emit(2,i+1,1);}else if(acc[i]<=-stepsPerClick){acc[i]=0;emit(2,i+1,-1);}}
 touch.poll(now);
 screen.setTouch(touch.online,touch.down,touch.x,touch.y);
 MpadPanelLink::State state;
 uint8_t id=0;
 uint32_t generation=0;
 const bool received=panelLink.take(state,id,generation);
 static uint32_t previousGeneration=0;
 static uint32_t lastClientUpdate=0;
 static bool clientSeen=false;
 const bool bleConnected=server->getConnectedCount()>0;
 if (generation!=previousGeneration) {
  screen.panel.reset(); previousGeneration=generation; clientSeen=false;
 }
 if (received && bleConnected) {
  const bool accepted=MpadPanelLink::valid(state);
  if (accepted) {
   screen.panel.set(state,now);
   lastClientUpdate=now;
   clientSeen=true;
  }
  const uint8_t ack[]={0xD1,1,id,uint8_t(accepted)};
  events->setValue(ack,sizeof(ack));events->notify();
 }
 MpadPanelLink::Lighting light;
 if (bleConnected && panelLink.takeLighting(light)) {
  const uint8_t ack[]={0xDF,1,light.sequence,uint8_t(lighting.set(light.settings,now))};
  events->setValue(ack,sizeof(ack));events->notify();
 }
 lighting.update(now);
 const uint8_t confirmation=panelLink.takeConfirmation();
 if (confirmation) screen.panel.confirm(confirmation==1,now);
 const uint32_t panelStart=micros();
 const bool pcReady=bleConnected && clientSeen && now-lastClientUpdate<25000u;
 MpadPanelLink::Discord discord;
 uint16_t avatars=0;
 if (pcReady && panelLink.takeDiscord(discord,avatars)) screen.panel.setDiscord(discord,avatars,panelLink);
 if (pcReady) {
  screen.panel.syncBriefing(panelLink);
  screen.panel.syncMediaTitle(panelLink);
  screen.panel.syncQuote(panelLink);
  MpadPanelLink::Helldiver diver;
  if (panelLink.takeHelldiver(diver)) screen.panel.setHelldiver(diver);
  screen.panel.syncGalaxy(panelLink);
 }
 screen.update(now,pcReady);
 const uint32_t panelUs=micros()-panelStart;
 if(panelUs>100) lastPanelUs=panelUs;
 uint8_t kind;uint16_t x,y;
 if (screen.panel.take(kind,x,y)) emitTouch(kind,x,y);
 delayMicroseconds(100);
}
