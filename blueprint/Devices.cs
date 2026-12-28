using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Management;
using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth;

internal sealed class DeviceEntry {
 public string Name,Type,Id,Connection="系统设备";
 public DateTime? Arrival;
 public bool Output,Default,Wireless,Connected=true;
 public int? Battery;
}

internal static class Devices {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoints {
  void EnumAudioEndpoints(int flow,int state,out Collection list);
  void GetDefaultAudioEndpoint(int flow,int role,out Endpoint endpoint);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Collection {
  void GetCount(out int count);
  void Item(int i,out Endpoint item);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoint {
  void Activate();
  void OpenPropertyStore(int mode,out Properties properties);
  void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
 }
 [StructLayout(LayoutKind.Sequential)]struct Key {public Guid fmt;public int id;}
 [StructLayout(LayoutKind.Explicit,Size=24)]struct Value {
  [FieldOffset(0)]public ushort type;
  [FieldOffset(8)]public IntPtr ptr;
  [FieldOffset(8)]public int number;
 }
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value value);
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Properties {
  void GetCount();
  void GetAt();
  void GetValue(ref Key key,out Value value);
 }
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]class Policy {}
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AudioPolicy {
  void GetMixFormat();void GetDeviceFormat();void ResetDeviceFormat();void SetDeviceFormat();
  void GetProcessingPeriod();void SetProcessingPeriod();void GetShareMode();void SetShareMode();
  void GetPropertyValue();void SetPropertyValue();
  void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }
 static void Release(object instance){if(instance!=null)Marshal.ReleaseComObject(instance);}
 static string Current(Endpoints system,int role){
  Endpoint device=null;
  try{system.GetDefaultAudioEndpoint(0,role,out device);string id;device.GetId(out id);return id;}
  catch(COMException){return null;}
  finally{Release(device);}
 }
 public static void SelectOutput(string id){
  var system=(Endpoints)new Enumerator();
  AudioPolicy policy=null;
  var original=new[]{Current(system,0),Current(system,1)};
  try{
   policy=(AudioPolicy)new Policy();
   for(int role=0;role<2;role++)if(original[role]!=id)policy.SetDefaultEndpoint(id,role);
   if(Current(system,0)!=id||Current(system,1)!=id)throw new InvalidOperationException();
  }catch{
   if(policy!=null)for(int i=0;i<2;i++)if(original[i]!=null&&Current(system,i)!=original[i])try{policy.SetDefaultEndpoint(original[i],i);}catch(COMException){}
   throw;
  }finally{Release(policy);Release(system);}
 }
 static void Audio(List<DeviceEntry> result){
  var system=(Endpoints)new Enumerator();
  Collection list=null;
  try{
   string current=Current(system,1);
   system.EnumAudioEndpoints(0,1,out list);
   int count;list.GetCount(out count);
   for(int i=0;i<count;i++){
    Endpoint device=null;Properties properties=null;
    try{
     list.Item(i,out device);
     string id;device.GetId(out id);
     device.OpenPropertyStore(0,out properties);
     var key=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
     Value value;properties.GetValue(ref key,out value);
     string name=value.type==31?Marshal.PtrToStringUni(value.ptr):"音频设备";
     PropVariantClear(ref value);
     key=new Key{fmt=new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"),id=0};
     properties.GetValue(ref key,out value);
     int form=value.number;PropVariantClear(ref value);
     string type=form==3||form==5?"耳机":form==1?"扬声器":form==8?"显示器音频":"音频输出";
     var entry=new DeviceEntry{Name=name,Type=type,Output=true,Default=id==current,Id=id};
     Describe(entry,@"SWD\MMDEVAPI\"+id);
     result.Add(entry);
    }catch(COMException){}finally{Release(properties);Release(device);}
   }
  }finally{Release(list);Release(system);}
 }
 static readonly string battery="{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
 static int? Charge(DeviceInformation item){
  object value;
  if(item.Properties.TryGetValue(battery,out value)&&value!=null){
   int n;
   if(int.TryParse(value.ToString(),out n)&&n>=0&&n<=100)return n;
  }
  return null;
 }
 static string BluetoothType(DeviceInformation item){
  object raw;
  if(item.Properties.TryGetValue("System.Devices.Aep.Bluetooth.Cod.Major",out raw)&&raw!=null){
   int code=Convert.ToInt32(raw);
   if(code==4)return "蓝牙音频";
   if(code==5)return "输入设备";
   if(code==2)return "手机";
   if(code==1)return "电脑";
  }
  return "蓝牙设备";
 }
 static async Task Bluetooth(List<DeviceEntry> result,bool paired){
  var selectors=new[]{BluetoothDevice.GetDeviceSelectorFromPairingState(true),BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)};
  var props=new[]{"System.Devices.Aep.IsConnected","System.Devices.Aep.Bluetooth.Cod.Major","System.Devices.Aep.DeviceAddress",battery};
  foreach(string selector in selectors){
   var entries=await Island.Run(DeviceInformation.FindAllAsync(selector,props,DeviceInformationKind.AssociationEndpoint));
   foreach(var item in entries){
    object status,address;
    bool connected=item.Properties.TryGetValue(props[0],out status)&&true.Equals(status);
    if(!paired&&!connected)continue;
    string id=item.Properties.TryGetValue(props[2],out address)&&address!=null?address.ToString():item.Id;
    var match=result.FirstOrDefault(d=>d.Wireless&&d.Id==id);
    if(match==null){
     match=new DeviceEntry{Name=String.IsNullOrWhiteSpace(item.Name)?"蓝牙设备":item.Name,Id=id,Type=BluetoothType(item),Wireless=true,Connected=connected,Connection="蓝牙"};
     result.Add(match);
    }
    match.Connected|=connected;
    if(connected)match.Battery=Charge(item)??match.Battery;
   }
  }
  foreach(var device in result.Where(d=>d.Wireless&&d.Connected&&!d.Output).ToList()){
   var output=result.FirstOrDefault(d=>d.Output&&d.Name.IndexOf(device.Name,StringComparison.OrdinalIgnoreCase)>=0);
   if(output!=null){output.Wireless=true;output.Connection="蓝牙";output.Battery=device.Battery;result.Remove(device);}
  }
 }
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
 static extern int CM_Locate_DevNodeW(out uint node,string id,int flags);
 [DllImport("cfgmgr32.dll")]
 static extern int CM_Get_Parent(out uint parent,uint node,int flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
 static extern int CM_Get_Device_IDW(uint node,System.Text.StringBuilder id,int length,int flags);
 [DllImport("cfgmgr32.dll")]
 static extern int CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,byte[] value,ref int size,int flags);
 static byte[] Property(uint node,string guid,int index,uint expected){
  var key=new Key{fmt=new Guid(guid),id=index};
  var buffer=new byte[1024];int size=buffer.Length;uint type;
  if(CM_Get_DevNode_PropertyW(node,ref key,out type,buffer,ref size,0)!=0||type!=expected)return null;
  return buffer;
 }
 static string BusName(uint node){
  var data=Property(node,"540B947E-8B40-45BC-A8A2-6A0B894CBDA2",4,18);
  return data==null?"":System.Text.Encoding.Unicode.GetString(data).TrimEnd('\0').Trim();
 }
 static void Describe(DeviceEntry entry,string instance){
  uint node;
  if(CM_Locate_DevNodeW(out node,instance,0)!=0)return;
  var level=Property(node,"104EA319-6EE2-4701-BD47-8DDBF425BBE5",2,3);
  if(level!=null&&level[0]<=100)entry.Battery=level[0];
  var filetime=Property(node,"83DA6326-97A6-4088-9453-A1923F573B29",102,16);
  if(filetime!=null){
   long ticks=BitConverter.ToInt64(filetime,0);
   if(ticks>0&&ticks<=DateTime.MaxValue.ToFileTimeUtc())entry.Arrival=DateTime.FromFileTime(ticks);
  }
  var id=new System.Text.StringBuilder(512);
  for(int depth=0;depth<8;depth++){
   id.Clear();
   if(CM_Get_Device_IDW(node,id,id.Capacity,0)!=0)break;
   string bus=id.ToString().Split('\\')[0].ToUpperInvariant();
   if(bus.StartsWith("BTH")){entry.Connection="蓝牙";entry.Wireless=true;break;}
   if(bus=="USB"||bus=="USBSTOR"){
    entry.Connection="USB";
    if(entry.Type=="键盘"||entry.Type=="鼠标"){
     string name=BusName(node);
     if(name.Length>0&&name!="USB 输入设备"&&name!="USB Input Device")entry.Name=name;
    }
    break;
   }
   if(bus=="ACPI"){
    if(entry.Connection=="系统设备")entry.Connection=entry.Name.Contains("PS/2")?"PS/2":"内置";
    break;
   }
   if(bus=="INTELAUDIO"||bus=="HDAUDIO"){entry.Connection="内置音频";break;}
   if(bus=="ROOT"){entry.Connection="虚拟设备";break;}
   if(bus=="DISPLAY")entry.Connection=BusName(node).StartsWith("Integrated",StringComparison.OrdinalIgnoreCase)?"内置屏幕":"显示接口";
   if(CM_Get_Parent(out node,node,0)!=0)break;
  }
 }
 public static DateTime? BootTime(){
  using(var query=new ManagementObjectSearcher("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
  using(var records=query.Get()){
   foreach(ManagementObject item in records)using(item)return ManagementDateTimeConverter.ToDateTime((string)item["LastBootUpTime"]);
  }
  return null;
 }
 static void Peripherals(List<DeviceEntry> result,bool enabled){
  using(var query=new ManagementObjectSearcher("SELECT Name,PNPClass,PNPDeviceID FROM Win32_PnPEntity WHERE Present=True AND ConfigManagerErrorCode=0 AND (PNPClass='Mouse' OR PNPClass='Keyboard' OR PNPClass='Monitor' OR PNPClass='Camera' OR PNPClass='Image' OR PNPClass='HIDClass' OR PNPClass='AudioEndpoint' OR PNPClass='WPD' OR PNPClass='Printer' OR PNPClass='USBDevice' OR PNPClass='Bluetooth' OR PNPClass='DiskDrive')"))
  using(var devices=query.Get()){
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(ManagementObject item in devices)using(item){
    string name=(string)item["Name"],kind=(string)item["PNPClass"],id=(string)item["PNPDeviceID"];
    if(String.IsNullOrWhiteSpace(name)||String.IsNullOrWhiteSpace(id))continue;
    if(kind=="Bluetooth"){
     var match=result.FirstOrDefault(d=>d.Connected&&d.Wireless&&!d.Output&&d.Name==name);
     if(match!=null)Describe(match,id);
     continue;
    }
    if(kind=="AudioEndpoint"){
     if(!id.StartsWith(@"SWD\MMDEVAPI\{0.0.1.",StringComparison.OrdinalIgnoreCase))continue;
    }else if(!enabled)continue;
    if(kind=="HIDClass"&&!name.Contains("Touchpad")&&!name.Contains("触摸板")&&!name.Contains("触控板")&&!name.Contains("触控笔"))continue;
    if(kind=="USBDevice"&&name.IndexOf("DFU",StringComparison.OrdinalIgnoreCase)>=0)continue;
    var type=kind=="Mouse"?"鼠标":kind=="Keyboard"?"键盘":kind=="Monitor"?"显示器":
     kind=="Camera"?"摄像头":kind=="Image"?"扫描仪":kind=="AudioEndpoint"?"麦克风":
     kind=="HIDClass"?(name.Contains("笔")?"触控笔":"触控板"):kind=="Printer"?"打印机":
     kind=="WPD"?"移动设备":kind=="DiskDrive"?"存储":"USB 设备";
    var entry=new DeviceEntry{Name=name,Type=type,Id=id};
    Describe(entry,id);
    if(kind=="DiskDrive"&&entry.Connection!="USB")continue;
    string group=kind=="Keyboard"||kind=="Mouse"?id.Split('&')[0]+"|"+entry.Name:entry.Id;
    if(!seen.Add(group+"|"+type))continue;
    result.Add(entry);
   }
  }
  result.RemoveAll(d=>d.Type=="鼠标"&&d.Connection=="内置"&&result.Any(t=>t.Type=="触控板"&&t.Id.Split('&')[0]==d.Id.Split('&')[0]));
  foreach(var device in result.Where(d=>d.Connected&&d.Wireless&&d.Type=="输入设备").ToList()){
   var input=result.FirstOrDefault(d=>d!=device&&d.Wireless&&(d.Type=="鼠标"||d.Type=="键盘")&&d.Name==device.Name);
   if(input!=null){input.Battery=device.Battery??input.Battery;result.Remove(device);}
  }
 }
 public static async Task<List<DeviceEntry>> Read(bool paired,bool peripherals){
  var result=new List<DeviceEntry>();
  Audio(result);
  try{await Bluetooth(result,paired);}catch(Exception){}
  try{Peripherals(result,peripherals);}catch(ManagementException){}
  return result.OrderByDescending(x=>x.Default).ThenByDescending(x=>x.Output).ThenByDescending(x=>x.Connected).ThenBy(x=>x.Name).ToList();
 }
}
