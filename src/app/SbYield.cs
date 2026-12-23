using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

// Shared by the engine and the independent restore guard, so both judge and restore a process the same way.
public sealed class SbMember {
 public int Id;
 public long Birth;
 public string Path;
 public IntPtr Handle;
 public bool Applied;
 public string End="";
}

public sealed class SbYieldSet : IDisposable {
 const uint Normal=0x20, Below=0x4000;
 const uint QueryLimited=0x1000, SetInformation=0x0200, Synchronize=0x100000;
 [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h,out long birth,out long exit,out long kernel,out long user);
 [DllImport("kernel32.dll",SetLastError=true)] static extern uint GetPriorityClass(IntPtr h);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetPriorityClass(IntPtr h,uint value);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder text,ref int size);
 [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr h,uint rights,out IntPtr token);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Entry {
  public uint size,usage,id;public IntPtr heap;public uint module,threads,parent;public int priority;public uint flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
 }
 [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr h,ref Entry e);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr h,ref Entry e);

 static readonly SecurityIdentifier Me=WindowsIdentity.GetCurrent().User;
 static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\";
 public readonly List<SbMember> Members=new List<SbMember>();
 public long AppliedAt;
 public int Restored, Ended, External, Children;

 static bool Birth(IntPtr h,out long ticks){
  long birth,exit,k,u;ticks=0;
  if(!GetProcessTimes(h,out birth,out exit,out k,out u)||birth<=0||exit!=0)return false;
  ticks=DateTime.FromFileTimeUtc(birth).Ticks;return true;
 }
 static bool Alive(IntPtr h){return WaitForSingleObject(h,0)==0x102;}
 static bool Mine(IntPtr h){
  IntPtr token;if(!OpenProcessToken(h,8,out token))return false;
  try{using(var id=new WindowsIdentity(token))return id.User==Me;}catch{return false;}finally{CloseHandle(token);}
 }
 // Accepts only a live process of this user, outside the Windows folder, at the ordinary priority. Anything uncertain is refused.
 public bool Add(int pid,long birth,string path){
  if(pid<=4||Members.Exists(x=>x.Id==pid))return false;
  IntPtr h=OpenProcess(QueryLimited|SetInformation|Synchronize,false,pid);
  if(h==IntPtr.Zero)return false;
  bool keep=false;
  try{
   long b;var text=new StringBuilder(1024);int size=text.Capacity;
   if(!Birth(h,out b)||b!=birth||!QueryFullProcessImageName(h,0,text,ref size))return false;
   string found=text.ToString();
   if(found.Length==0||found.StartsWith(Windows,StringComparison.OrdinalIgnoreCase))return false;
   if(!string.IsNullOrEmpty(path)&&!found.Equals(path,StringComparison.OrdinalIgnoreCase))return false;
   if(GetPriorityClass(h)!=Normal||!Mine(h))return false;
   Members.Add(new SbMember{Id=pid,Birth=birth,Path=found,Handle=h});keep=true;return true;
  }finally{if(!keep)CloseHandle(h);}
 }
 // Keeps only the processes that the restore guard has confirmed on its own.
 public void Keep(int[] confirmed){
  for(int i=Members.Count-1;i>=0;i--)if(Array.IndexOf(confirmed,Members[i].Id)<0){CloseHandle(Members[i].Handle);Members.RemoveAt(i);}
 }
 public string Ticket(int parent,long parentBirth,int maxMs){
  var s=new StringBuilder();s.Append(parent).Append('\t').Append(parentBirth).Append('\t').Append(maxMs).Append('\n');
  foreach(var m in Members)s.Append(m.Id).Append('\t').Append(m.Birth).Append('\t').Append(m.Path).Append('\n');
  return s.ToString();
 }
 public int[] Ids(){return Members.ConvertAll(x=>x.Id).ToArray();}
 public string[] Keys(){return Members.FindAll(x=>x.Applied).ConvertAll(x=>x.Id+":"+x.Birth).ToArray();}
 public int Apply(){
  AppliedAt=DateTime.UtcNow.Ticks;int n=0;
  foreach(var m in Members){
   if(!Alive(m.Handle)||GetPriorityClass(m.Handle)!=Normal)continue;
   m.Applied=true;
   if(SetPriorityClass(m.Handle,Below)&&GetPriorityClass(m.Handle)==Below)n++;
   else if(GetPriorityClass(m.Handle)==Normal)m.Applied=false;
  }
  return n;
 }
 // The guard never lowers a priority itself. It only takes responsibility for putting these back.
 public void Adopt(){AppliedAt=DateTime.UtcNow.Ticks;foreach(var m in Members)m.Applied=true;}
 // How many adjusted processes are still ours to restore.
 public int Check(){
  int n=0;
  foreach(var m in Members){
   if(!m.Applied||m.End!="")continue;
   if(!Alive(m.Handle)){m.End="ended";Ended++;}
   else if(GetPriorityClass(m.Handle)!=Below){m.End="external";External++;}
   else n++;
  }
  return n;
 }
 public string EndReason(){return External>0?"priority-changed-externally":"target-ended";}
 public void Restore(){
  Check();bool failed=false;
  foreach(var m in Members){
   if(!m.Applied||m.End!="")continue;
   if(SetPriorityClass(m.Handle,Normal)&&GetPriorityClass(m.Handle)==Normal){m.End="restored";Restored++;}
   else if(!Alive(m.Handle)){m.End="ended";Ended++;}
   else failed=true;
  }
  RestoreChildren();
  if(failed)throw new Win32Exception("Restore verification failed");
 }
 // A process started by a lowered one inherits the lower priority. Put those back too.
 void RestoreChildren(){
  if(AppliedAt==0)return;
  var born=new Dictionary<int,long>();foreach(var m in Members)if(m.Applied)born[m.Id]=m.Birth;
  if(born.Count==0)return;
  var parents=new List<KeyValuePair<int,int>>();
  IntPtr snap=CreateToolhelp32Snapshot(2,0);if(snap.ToInt64()==-1)return;
  try{var e=new Entry();e.size=(uint)Marshal.SizeOf(typeof(Entry));if(Process32First(snap,ref e))do{parents.Add(new KeyValuePair<int,int>((int)e.id,(int)e.parent));}while(Process32Next(snap,ref e));}
  finally{CloseHandle(snap);}
  bool more=true;
  for(int pass=0;more&&pass<8;pass++){
   more=false;
   foreach(var p in parents){
    long parentBirth,b;
    if(born.ContainsKey(p.Key)||!born.TryGetValue(p.Value,out parentBirth))continue;
    IntPtr h=OpenProcess(QueryLimited|SetInformation|Synchronize,false,p.Key);if(h==IntPtr.Zero)continue;
    try{
     if(!Birth(h,out b)||b<parentBirth||b<AppliedAt)continue;
     born[p.Key]=b;more=true;
     if(GetPriorityClass(h)==Below&&Mine(h)&&SetPriorityClass(h,Normal))Children++;
    }finally{CloseHandle(h);}
   }
  }
 }
 public void Dispose(){foreach(var m in Members)CloseHandle(m.Handle);Members.Clear();}
}
