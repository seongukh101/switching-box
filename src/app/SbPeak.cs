using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

// Which app used how much CPU and memory since the last look. Names and numbers only: no titles, paths, documents or keys.
public static class SbPeak {
 [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind,IntPtr buffer,int size,out int needed);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int how);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 sealed class Row { public int Id,Parent,Session;public string Name;public long Birth,Ticks,Mem;public uint Faults;public double Cpu; }
 sealed class App { public string Name,Key="";public double Cpu,Best=-1;public long Mem,Born=long.MaxValue;public int N;public bool Front,Own,Sys=true;public List<int> Ids=new List<int>(); }
 static IntPtr buffer=IntPtr.Zero;static int capacity=0;
 static Dictionary<int,Row> before=new Dictionary<int,Row>();
 static long beforeAt=0;
 static Dictionary<string,int[]> known=new Dictionary<string,int[]>();
 static readonly int session=Process.GetCurrentProcess().SessionId;

 static List<Row> Snapshot(){
  int needed,code;
  while((code=NtQuerySystemInformation(5,buffer,capacity,out needed))==unchecked((int)0xC0000004)){
   if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);
   capacity=needed+65536;buffer=Marshal.AllocHGlobal(capacity);
  }
  if(code!=0)throw new InvalidOperationException("Process list unavailable");
  var list=new List<Row>();long at=buffer.ToInt64();
  while(true){
   IntPtr p=new IntPtr(at);int next=Marshal.ReadInt32(p,0);int length=(ushort)Marshal.ReadInt16(p,56);IntPtr text=Marshal.ReadIntPtr(p,64);
   var r=new Row{Id=(int)Marshal.ReadInt64(p,80),Parent=(int)Marshal.ReadInt64(p,88),Session=Marshal.ReadInt32(p,100),
    Birth=Marshal.ReadInt64(p,32),Ticks=Marshal.ReadInt64(p,40)+Marshal.ReadInt64(p,48),Mem=Marshal.ReadInt64(p,8),Faults=(uint)Marshal.ReadInt32(p,16)};
   r.Name=text==IntPtr.Zero?"":Marshal.PtrToStringUni(text,length/2);
   if(r.Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))r.Name=r.Name.Substring(0,r.Name.Length-4);
   r.Birth=r.Birth>0?DateTime.FromFileTimeUtc(r.Birth).Ticks:0;
   if(r.Id>0)list.Add(r);
   if(next==0)break;at+=next;
  }
  return list;
 }
 static Row Up(Dictionary<int,Row> all,Row r){Row p;return all.TryGetValue(r.Parent,out p)&&p.Id!=r.Id&&p.Birth>0&&p.Birth<=r.Birth?p:null;}
 static void Text(StringBuilder s,string v){
  s.Append('"');foreach(char c in v){if(c=='"'||c=='\\')s.Append('\\').Append(c);else if(c<32||c>=0xD800&&c<=0xDFFF)s.Append('?');else s.Append(c);}s.Append('"');
 }
 public static string Read(int host){
  if(IntPtr.Size!=8)throw new NotSupportedException();
  long now=DateTime.UtcNow.Ticks;var rows=Snapshot();
  var all=new Dictionary<int,Row>();foreach(var r in rows)all[r.Id]=r;
  long span=now-beforeAt;bool fresh=beforeAt>0&&span>=5000000&&span<=120000000;int cores=Environment.ProcessorCount;
  int front;GetWindowThreadProcessId(GetForegroundWindow(),out front);
  double faults=0;var apps=new Dictionary<string,App>();
  foreach(var r in rows){
   Row old;
   if(fresh){
    if(before.TryGetValue(r.Id,out old)&&old.Birth==r.Birth){r.Cpu=100.0*Math.Max(0,r.Ticks-old.Ticks)/((double)span*cores);faults+=unchecked(r.Faults-old.Faults);}
    else if(r.Birth>=beforeAt){r.Cpu=100.0*r.Ticks/((double)span*cores);faults+=r.Faults;}
   }
   bool own=false;string name=r.Name.Length>0?r.Name:"System";
   Row up=r;for(int i=0;i<32&&up!=null;i++){if(up.Id==host){own=true;break;}up=Up(all,up);}
   if(own)name="스위칭 박스";
   else if(name.Equals("msedgewebview2",StringComparison.OrdinalIgnoreCase)){
    up=r;for(int i=0;i<32&&up!=null&&up.Name.Equals("msedgewebview2",StringComparison.OrdinalIgnoreCase);i++)up=Up(all,up);
    if(up!=null&&up.Session==r.Session&&!up.Name.Equals("svchost",StringComparison.OrdinalIgnoreCase))name=up.Name;
   }
   App a;if(!apps.TryGetValue(name,out a))apps[name]=a=new App{Name=name};
   a.Cpu+=r.Cpu;a.Mem+=r.Mem;a.N++;a.Own|=own;a.Front|=r.Id==front;
   if(r.Birth>0)a.Born=Math.Min(a.Born,r.Birth);
   if(r.Session==session){a.Sys=false;a.Ids.Add(r.Id);double score=r.Cpu*1e6+r.Mem/1e6;if(r.Birth>0&&score>a.Best){a.Best=score;a.Key=r.Id+":"+r.Birth;}}
  }
  before=all;beforeAt=now;
  var keys=new Dictionary<string,int[]>();var s=new StringBuilder(4096);var inv=CultureInfo.InvariantCulture;
  s.Append("{\"ts\":").Append((now-621355968000000000L)/10000).Append(",\"span\":").Append(fresh?span/10000:0)
   .Append(",\"faults\":").Append(fresh?(faults*1e7/span).ToString("0",inv):"null").Append(",\"apps\":[");
  bool first=true;
  foreach(var a in apps.Values){
   if(a.Cpu<.3&&a.Mem<40L*1048576&&!a.Front)continue;
   if(!first)s.Append(',');first=false;
   s.Append("{\"app\":");Text(s,a.Name);
   s.Append(",\"cpu\":").Append(fresh?a.Cpu.ToString("0.0",inv):"null").Append(",\"mem\":").Append(a.Mem/1048576).Append(",\"n\":").Append(a.N)
    .Append(",\"age\":").Append(a.Born==long.MaxValue?-1:(now-a.Born)/10000000).Append(",\"front\":").Append(a.Front?"true":"false")
    .Append(",\"own\":").Append(a.Own?"true":"false").Append(",\"sys\":").Append(a.Sys?"true":"false").Append(",\"key\":\"").Append(a.Key).Append("\"}");
   if(a.Key!=""&&!a.Own)keys[a.Key]=a.Ids.ToArray();
  }
  known=keys;return s.Append("]}").ToString();
 }
 public static bool Known(string key){return key!=null&&known.ContainsKey(key);}
 // Brings the app's own window forward so the person can save and close it themselves. Nothing is closed here.
 public static bool ShowApp(string key){
  int[] ids;if(key==null||!known.TryGetValue(key,out ids))return false;
  foreach(int id in ids){
   try{using(var p=Process.GetProcessById(id)){
    IntPtr h=p.MainWindowHandle;if(h==IntPtr.Zero)continue;
    if(IsIconic(h))ShowWindowAsync(h,9);
    return SetForegroundWindow(h);
   }}catch{}
  }
  return false;
 }
}
