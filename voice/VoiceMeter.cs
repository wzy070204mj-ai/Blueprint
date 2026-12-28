using System;
using System.Runtime.InteropServices;
class VoiceMeter:IDisposable {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Devices{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ListDevices{void Skip();void GetDefaultAudioEndpoint(int flow,int role,out Device result);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device{void Activate(ref Guid id,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object obj);}
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Meter{void GetPeakValue(out float level);}
 Meter meter;
 public VoiceMeter(){
  try{
   var list=(ListDevices)new Devices();Device device;list.GetDefaultAudioEndpoint(1,0,out device);
   object o;var id=typeof(Meter).GUID;device.Activate(ref id,23,IntPtr.Zero,out o);meter=(Meter)o;
   Marshal.ReleaseComObject(device);Marshal.ReleaseComObject(list);
  }catch{}
 }
 public int Peak(){try{if(meter!=null){float level;meter.GetPeakValue(out level);return Math.Min(100,(int)(level*340));}}catch{}return 0;}
 public void Dispose(){if(meter!=null)Marshal.ReleaseComObject(meter);}
}
