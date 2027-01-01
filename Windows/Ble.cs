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
 readonly CancellationTokenSource stop=new(); BluetoothLEDevice? device; GattSession? session; GattDeviceService? service; GattCharacteristic? characteristic;
 public event Action<string>? Status; public event Action<byte,byte,sbyte>? Packet;
 public void Start()=>_ = Task.Run(Run);
 async Task<(ulong Address, BluetoothAddressType Type)> FindAddress(){
  var found=new TaskCompletionSource<(ulong, BluetoothAddressType)>(TaskCreationOptions.RunContinuationsAsynchronously);
  var watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Active};
  watcher.Received+=(_,e)=>{
   // Windows can deliver the service UUID in a separate scan response.
   if(e.Advertisement.ServiceUuids.Contains(Service) || string.Equals(e.Advertisement.LocalName,"M'PAD",StringComparison.Ordinal))
    found.TrySetResult((e.BluetoothAddress,e.BluetoothAddressType));
  };
  watcher.Stopped+=(_,e)=>{
   if(e.Error!=BluetoothError.Success) found.TrySetException(new InvalidOperationException($"Recherche Bluetooth arrêtée ({e.Error})"));
  };
  watcher.Start();
  try{return await found.Task.WaitAsync(TimeSpan.FromSeconds(15),stop.Token);}
  finally{watcher.Stop();}
 }
 // MaintainConnection is asynchronous: Windows may return the device object
 // before the radio link is ready, especially after a cold boot.
 async Task WaitForLink(CancellationToken token){
  for(int i=0;i<32;i++){
   token.ThrowIfCancellationRequested();
   if(device!.ConnectionStatus==BluetoothConnectionStatus.Connected ||
      session!.SessionStatus==GattSessionStatus.Active) return;
   await Task.Delay(250,token);
  }
  // An uncached GATT request also triggers a connection on Windows.
 }
 async Task DiscoverService(CancellationToken token){
  for(int attempt=0;attempt<3;attempt++){
   var sr=await device!.GetGattServicesForUuidAsync(Service,BluetoothCacheMode.Uncached).AsTask(token);
   foreach(var candidate in sr.Services){
    if(sr.Status==GattCommunicationStatus.Success&&candidate.Uuid==Service&&service==null) service=candidate;
    else candidate.Dispose();
   }
   if(service!=null) return;
   if(sr.Status!=GattCommunicationStatus.Unreachable||attempt==2)
    throw new InvalidOperationException(sr.Status==GattCommunicationStatus.Success?"Service absent":sr.Status.ToString());
   await Task.Delay(1000,token);
  }
 }
 static void Release(Action cleanup){
  try{cleanup();}catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
 }
 void ResetConnection(){
  panelRx=null;
  pendingAck?.TrySetResult(false);
  pendingLighting?.TrySetResult(null);
  var oldCharacteristic=characteristic; characteristic=null;
  if(oldCharacteristic!=null) Release(()=>oldCharacteristic.ValueChanged-=Received);
  var oldService=service; service=null;
  var oldSession=session; session=null;
  var oldDevice=device; device=null;
  if(oldSession!=null) Release(()=>oldSession.MaintainConnection=false);
  if(oldService!=null) Release(oldService.Dispose);
  if(oldSession!=null) Release(oldSession.Dispose);
  if(oldDevice!=null) Release(oldDevice.Dispose);
 }
 async Task Run(){while(!stop.IsCancellationRequested){
  string step="Recherche Bluetooth";
  try{
   Status?.Invoke(step+"…");
   var address=await FindAddress();
   using var attempt=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
   attempt.CancelAfter(TimeSpan.FromSeconds(45));
   var token=attempt.Token;
   step="Ouverture du périphérique BLE";
   Status?.Invoke("M’PAD détecté — connexion…");
   device=await BluetoothLEDevice.FromBluetoothAddressAsync(address.Address,address.Type).AsTask(token);
   if(device==null)throw new InvalidOperationException("Appareil inaccessible");
   step="Activation de la session BLE";
   session=await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(token);
   if(session==null)throw new InvalidOperationException("Session inaccessible");
   if(session.CanMaintainConnection){
    session.MaintainConnection=true;
    await WaitForLink(token);
   }
   step="Lecture du service BLE";
   await DiscoverService(token);
   step="Lecture des caractéristiques BLE";
   var cr=await service!.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(token);
   if(cr.Status!=GattCommunicationStatus.Success) throw new InvalidOperationException(cr.Status.ToString());
   characteristic=cr.Characteristics.FirstOrDefault(c=>c.Uuid==Event);
   if(characteristic==null)throw new InvalidOperationException("Caractéristique absente");
   var properties=characteristic.CharacteristicProperties;
   var subscription=(properties & GattCharacteristicProperties.Notify)!=0
    ? GattClientCharacteristicConfigurationDescriptorValue.Notify
    : (properties & GattCharacteristicProperties.Indicate)!=0
     ? GattClientCharacteristicConfigurationDescriptorValue.Indicate
     : throw new InvalidOperationException("Notifications BLE non prises en charge");
   characteristic.ValueChanged+=Received;
   step="Abonnement aux boutons";
   var result=await characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(subscription).AsTask(token);
   if(result!=GattCommunicationStatus.Success)throw new InvalidOperationException(result.ToString());
   token.ThrowIfCancellationRequested();
   panelRx=cr.Characteristics.FirstOrDefault(c=>c.Uuid==PanelRx);
   attempt.CancelAfter(Timeout.InfiniteTimeSpan);
   Status?.Invoke("Connecté");
   // Allow a short grace period for Windows to update the connection status.
   int disconnected=0;
   while(!stop.IsCancellationRequested){
    await Task.Delay(750,stop.Token);
    disconnected=device.ConnectionStatus==BluetoothConnectionStatus.Connected?0:disconnected+1;
    if(disconnected>=2) break;
   }
   if(!stop.IsCancellationRequested) Status?.Invoke("Déconnecté — nouvelle recherche");
  }catch(OperationCanceledException) when(stop.IsCancellationRequested){break;}
  catch(Exception ex){
   var cause=ex.GetBaseException();
   var detail=cause.Message.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??cause.GetType().Name;
   Status?.Invoke(ex is TimeoutException&&step=="Recherche Bluetooth"?"M’PAD introuvable — nouvelle recherche":
    ex is OperationCanceledException?$"{step} — délai dépassé, nouvelle tentative":$"{step} — {detail} (0x{cause.HResult:X8})");
  }finally{ResetConnection();}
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
