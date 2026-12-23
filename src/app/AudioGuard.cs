
using System;using System.Collections.Generic;using System.Runtime.InteropServices;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class SbDevices{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbDeviceEnumerator { void EnumAudioEndpoints(int flow,uint state,out SbDeviceCollection c); }
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbDeviceCollection { void GetCount(out uint n);void Item(uint i,out SbDevice v); }
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbDevice { void Activate(ref Guid id,uint context,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object obj); }
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbAudioManager {
 void Unused1();void Unused2();void GetSessionEnumerator(out SbAudioSessions e);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbAudioSessions { void GetCount(out int n);void GetSession(int i,out SbAudioControl c); }
[ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbAudioControl { }
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SbAudioControl2 {
 void GetState(out int state);void U2();void U3();void U4();void U5();void U6();void U7();void U8();void U9();void U10();void U11();[PreserveSig] int GetProcessId(out uint pid);
}
public static class SbAudioGuard {
 public static int[] Active() {
  var ids=new HashSet<int>(); SbDeviceEnumerator e=null;SbDeviceCollection endpoints=null;
  try {
   e=(SbDeviceEnumerator)new SbDevices();
   e.EnumAudioEndpoints(2,1,out endpoints);uint n;endpoints.GetCount(out n);
   for(uint i=0;i<n;i++){
    SbDevice device=null;object m=null;SbAudioSessions ss=null;
    try{
     endpoints.Item(i,out device);var g=typeof(SbAudioManager).GUID;device.Activate(ref g,23,IntPtr.Zero,out m);
     ((SbAudioManager)m).GetSessionEnumerator(out ss);int count;ss.GetCount(out count);
     for(int j=0;j<count;j++){SbAudioControl c=null;try {
       ss.GetSession(j,out c);var c2=(SbAudioControl2)c;
       int state;c2.GetState(out state);if(state!=1)continue;
       uint pid;int hr=c2.GetProcessId(out pid);if(hr!=0)throw new InvalidOperationException("Audio session ownership is ambiguous");if(pid!=0)ids.Add((int)pid);
     }finally{if(c!=null)Marshal.ReleaseComObject(c);}}
    }finally{if(ss!=null)Marshal.ReleaseComObject(ss);if(m!=null)Marshal.ReleaseComObject(m);if(device!=null)Marshal.ReleaseComObject(device);}
   }
  }finally{if(endpoints!=null)Marshal.ReleaseComObject(endpoints);if(e!=null)Marshal.ReleaseComObject(e);}
  var result=new int[ids.Count];ids.CopyTo(result);return result;
 }
}
