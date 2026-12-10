using System;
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
  Status?.Invoke("Connecté");
  while(!stop.IsCancellationRequested&&device.ConnectionStatus==BluetoothConnectionStatus.Connected)await Task.Delay(750,stop.Token);
 }catch(OperationCanceledException){break;}
 catch(Exception ex){
  var detail=ex.Message.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??ex.GetType().Name;
  Status?.Invoke(ex is TimeoutException?"M’PAD introuvable — nouvelle recherche":$"{step} — {detail} (0x{ex.HResult:X8})");
 }finally{if(characteristic!=null)characteristic.ValueChanged-=Received;characteristic=null;service?.Dispose();service=null;device?.Dispose();device=null;}
 try{await Task.Delay(3000,stop.Token);}catch(OperationCanceledException){break;}
 }}
 void Received(GattCharacteristic sender,GattValueChangedEventArgs e){using var reader=DataReader.FromBuffer(e.CharacteristicValue);if(reader.UnconsumedBufferLength==3)Packet?.Invoke(reader.ReadByte(),reader.ReadByte(),unchecked((sbyte)reader.ReadByte()));}
 public void Dispose()=>stop.Cancel();
}
