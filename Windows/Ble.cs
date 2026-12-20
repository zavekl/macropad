using System;
using System.Buffers.Binary;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;
namespace MPAD;
sealed class Ble : IDisposable {
 static readonly Guid Service=new("6e400001-b5a3-f393-e0a9-e50e24dcca9e"), Event=new("6e400003-b5a3-f393-e0a9-e50e24dcca9e");
 static readonly Guid PanelRx=new("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
 volatile GattCharacteristic? panelRx;
 readonly SemaphoreSlim writes=new(1);
 volatile TaskCompletionSource<bool>? pendingAck;
 volatile int pendingId;
 byte sequence, lightingSequence;
 volatile TaskCompletionSource<bool?>? pendingLighting;
 volatile int pendingLightingId;
 public bool PanelAvailable => panelRx != null;
 public event Action<byte,ushort,ushort>? Touch;
 readonly CancellationTokenSource stop=new(); BluetoothLEDevice? device; GattDeviceService? service; GattCharacteristic? characteristic;
 public event Action<string>? Status; public event Action<byte,byte,sbyte>? Packet;
 public void Start()=>_ = Task.Run(Run);
 async Task<(ulong Address, BluetoothAddressType Type)> FindAddress(){
  var found=new TaskCompletionSource<(ulong, BluetoothAddressType)>(TaskCreationOptions.RunContinuationsAsynchronously);
  var watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Active};
  watcher.Received+=(_,e)=>{
   // Windows can deliver the service UUID in a separate scan response.
   if(e.Advertisement.ServiceUuids.Contains(Service)) found.TrySetResult((e.BluetoothAddress,e.BluetoothAddressType));
  };
  watcher.Stopped+=(_,e)=>{
   if(e.Error!=BluetoothError.Success) found.TrySetException(new InvalidOperationException($"Recherche Bluetooth arrêtée ({e.Error})"));
  };
  watcher.Start();
  try{return await found.Task.WaitAsync(TimeSpan.FromSeconds(15),stop.Token);}
  finally{watcher.Stop();}
 }
 async Task Run(){while(!stop.IsCancellationRequested){
 string step="Recherche Bluetooth";
 try{
  Status?.Invoke(step+"…");
  var address=await FindAddress();
  step="Ouverture du périphérique BLE";
  Status?.Invoke("M’PAD détecté — connexion…");
  device=await BluetoothLEDevice.FromBluetoothAddressAsync(address.Address,address.Type);
  if(device==null)throw new InvalidOperationException("Appareil inaccessible");
  step="Lecture du service BLE";
  var sr=await device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
  foreach(var candidate in sr.Services){
   if(candidate.Uuid==Service&&service==null) service=candidate;
   else candidate.Dispose();
  }
  if(sr.Status!=GattCommunicationStatus.Success||service==null)
   throw new InvalidOperationException(sr.Status==GattCommunicationStatus.Success?"Service absent":sr.Status.ToString());
  step="Lecture des caractéristiques BLE";
  var cr=await service.GetCharacteristicsForUuidAsync(Event,BluetoothCacheMode.Uncached);
  if(cr.Status!=GattCommunicationStatus.Success||cr.Characteristics.Count==0)
   throw new InvalidOperationException(cr.Status==GattCommunicationStatus.Success?"Caractéristique absente":cr.Status.ToString());
  characteristic=cr.Characteristics[0];
  characteristic.ValueChanged+=Received;
  step="Abonnement aux boutons";
  var result=await characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify);
  if(result!=GattCommunicationStatus.Success)throw new InvalidOperationException(result.ToString());
  var panel=await service.GetCharacteristicsForUuidAsync(PanelRx,BluetoothCacheMode.Uncached);
  if(panel.Status==GattCommunicationStatus.Success) panelRx=panel.Characteristics.FirstOrDefault();
  Status?.Invoke("Connecté");
  while(!stop.IsCancellationRequested&&device.ConnectionStatus==BluetoothConnectionStatus.Connected)await Task.Delay(750,stop.Token);
 }catch(OperationCanceledException){break;}
 catch(Exception ex){
  var detail=ex.Message.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??ex.GetType().Name;
  Status?.Invoke(ex is TimeoutException?"M’PAD introuvable — nouvelle recherche":$"{step} — {detail} (0x{ex.HResult:X8})");
 }finally{panelRx=null;pendingAck?.TrySetResult(false);pendingLighting?.TrySetResult(null);if(characteristic!=null)characteristic.ValueChanged-=Received;characteristic=null;service?.Dispose();service=null;device?.Dispose();device=null;}
 try{await Task.Delay(3000,stop.Token);}catch(OperationCanceledException){break;}
 }}
 void Received(GattCharacteristic sender,GattValueChangedEventArgs e){
  using var reader=DataReader.FromBuffer(e.CharacteristicValue);
  var bytes=new byte[reader.UnconsumedBufferLength];reader.ReadBytes(bytes);
  if(bytes.Length==3 && bytes[0] is 1 or 2) Packet?.Invoke(bytes[0],bytes[1],unchecked((sbyte)bytes[2]));
  else if(bytes.Length==4 && bytes[0]==0xD1 && bytes[1]==1 && bytes[2]==pendingId)
   pendingAck?.TrySetResult(bytes[3]==1);
  else if(bytes.Length==4 && bytes[0]==0xDF && bytes[1]==1 && bytes[2]==pendingLightingId)
   pendingLighting?.TrySetResult(bytes[3]==1);
  else if(bytes.Length==7 && bytes[0]==0xD2 && bytes[1]==1)
   Touch?.Invoke(bytes[2],BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(3)),BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(5)));
 }
 public async Task<bool> SendPanel(byte[] payload){
  if(payload.Length is not (194 or 290 or 292 or 294) || panelRx==null) return false;
  await writes.WaitAsync();
  try{
   var target=panelRx;
   if(target==null) return false;
   byte id=++sequence;
   var ack=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
   pendingId=id;pendingAck=ack;
   for(int offset=0;offset<payload.Length;offset+=15){
    if(panelRx!=target) return false;
    int size=Math.Min(15,payload.Length-offset);
    byte[] packet=new byte[5+size];
    packet[0]=0xD4;packet[1]=(byte)(payload.Length==194?1:payload.Length==290?2:payload.Length==292?3:4);packet[2]=id;packet[3]=(byte)(offset/15);packet[4]=(byte)((payload.Length+14)/15);
    Array.Copy(payload,offset,packet,5,size);
    if(!await WritePanel(target,packet)) return false;
   }
   return await ack.Task.WaitAsync(TimeSpan.FromSeconds(3),stop.Token);
  }catch(Exception){return false;}
  finally{pendingAck=null;writes.Release();}
 }
 public async Task<bool?> SendLighting(byte mode,byte count,byte brightness,byte red,byte green,byte blue)
 {
  var ack=new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
  try {
   await writes.WaitAsync(stop.Token);
   try {
    if(panelRx is not { } target) return null;
    byte id=++lightingSequence;
    pendingLightingId=id;pendingLighting=ack;
    if(!await WritePanel(target,[0xDE,1,id,mode,count,brightness,red,green,blue])) return null;
   } finally { writes.Release(); }
   return await ack.Task.WaitAsync(TimeSpan.FromSeconds(2),stop.Token);
  }catch(Exception){return null;}
  finally { if(pendingLighting==ack) pendingLighting=null; }
 }
 public async Task<bool> SendDiscord(byte[] packet){
  await writes.WaitAsync();
  try{return panelRx is { } target && await WritePanel(target,packet);}
  catch(Exception){return false;}
  finally{writes.Release();}
 }
 public async Task<bool> SendPanelData(byte kind,ushort id,byte slot,byte[] data,Func<bool> current){
  var target=panelRx;
  if(target==null) return false;
  const int header=7;
  try {
   int capacity=Math.Clamp(target.Service.Session.MaxPduSize-3,20,244)-header;
   for(int offset=0;offset<data.Length;){
    if(!current()) return false;
    int length=Math.Min(capacity,data.Length-offset);
    var packet=new byte[header+length];
    packet[0]=kind;
    BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(1),id);
    packet[3]=slot;
    BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(4),(ushort)offset);
    packet[6]=(byte)(offset+length==data.Length?1:0);
    data.AsSpan(offset,length).CopyTo(packet.AsSpan(header));
    await writes.WaitAsync(stop.Token);
    try {
     if(panelRx!=target || !current()) return false;
     if(!await WritePanel(target,packet)){
      if(capacity==20-header) return false;
      capacity=20-header;
      continue;
     }
    } finally { writes.Release(); }
    offset+=length;
   }
   return true;
  }catch(Exception){return false;}
 }
 public async Task ConfirmTouch(bool succeeded){
  await writes.WaitAsync();
  try{if(panelRx is { } target) await WritePanel(target,new byte[]{0xD5,1,succeeded?(byte)1:(byte)2,0});}
  catch(Exception){ }
  finally{writes.Release();}
 }
 static async Task<bool> WritePanel(GattCharacteristic target,byte[] bytes){
  using var writer=new DataWriter();writer.WriteBytes(bytes);
  return await target.WriteValueAsync(writer.DetachBuffer(),GattWriteOption.WriteWithResponse)==GattCommunicationStatus.Success;
 }
 public void Dispose()=>stop.Cancel();
}
