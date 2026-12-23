using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Text;

public sealed class SbCpuSample {
 public long Seq;
 public double At, Start, Span, Cpu;
 public bool Valid;
 public Dictionary<int,SbCpuPoint> Points = new Dictionary<int,SbCpuPoint>();
 public Dictionary<int,long> Births = new Dictionary<int,long>();
}
public sealed class SbCpuPoint {
 public long Birth, Ticks;
 public double Share;
 public string Name;
}
// Processes with the same name in one parent-child tree, such as the pieces of a browser or a chat app.
public sealed class SbGroup {
 public string Key,Name;public double Share;public List<int> Ids=new List<int>();
}
public sealed class SbInstantGate {
 public string Reason;public double Cpu,Share;
}
public sealed class SbCpuSampler : IDisposable {
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights, bool inherit, int pid);
 [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h,out long birth,out long exit,out long kernel,out long user);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int pid,out int session);
 const int Capacity=64;
 readonly Queue<SbCpuSample> queue=new Queue<SbCpuSample>();
 readonly object gate=new object();
 readonly Stopwatch sw; readonly int session, me, owner, fixture, injectGap;
 readonly ManualResetEvent stop=new ManualResetEvent(false);
 readonly Thread t;readonly bool renew;
 public SbCpuSampler(Stopwatch clock,int sid,int pid,int parent,int qa,int gap,bool qaRenew){
  sw=clock;session=sid;me=pid;owner=parent;fixture=qa;injectGap=gap;renew=qaRenew;
  t=new Thread(Run);t.IsBackground=true;t.Start();
 }
 public SbCpuSample[] After(long seq) {
  lock(gate) { return Array.FindAll(queue.ToArray(),x=>x.Seq>seq); }
 }
 public SbInstantGate Instant(int pid,long utcTicks,double maxAge,double minimumEnd) {
  SbCpuSample[] recent=After(0);
  return Evaluate(recent.Length==0?null:recent[recent.Length-1],pid,utcTicks,sw.Elapsed.TotalSeconds,maxAge,minimumEnd);
 }
 public static SbInstantGate Evaluate(SbCpuSample last,int pid,long birth,double now,double maxAge,double minimumEnd) {
  var result=new SbInstantGate();
  if(last==null||!last.Valid||last.At<minimumEnd||now-last.At>maxAge){result.Reason="stale-or-missing-sample";return result;}
  SbCpuPoint pt;
  if(!last.Points.TryGetValue(pid,out pt)){result.Reason="process-sample-missing";return result;}
  if(pt.Birth!=birth){result.Reason="process-replaced";return result;}
  result.Cpu=last.Cpu;result.Share=pt.Share;
  if(last.Cpu<75||pt.Share<5)result.Reason="load-cooled";
  return result;
 }
 public bool Fresh(int pid,long utcTicks,double maxAge,double minimumEnd) {
  SbCpuSample[] recent=After(0);
  if(recent.Length==0)return false;
  var last=recent[recent.Length-1];
  if(last.At<minimumEnd || sw.Elapsed.TotalSeconds-last.At>maxAge)return false;
  double high=0, low=0, end=last.At, expected=end;
  for(int i=recent.Length-1;i>=0;i--){
   var s=recent[i];SbCpuPoint pt;
   if(!s.Valid || Math.Abs(s.At-expected)>0.01 || !s.Points.TryGetValue(pid,out pt) || pt.Birth!=utcTicks)break;
   double width=s.At-Math.Max(s.Start,end-3);
   if(width<=0)break;
   if(s.Cpu>=75 && pt.Share>=5)high+=width;
   else { if(i==recent.Length-1) return false; low+=width; }
   if(low>0.800001)break;
   if(high>=2)return true;
   expected=s.Start;
  }
  return false;
 }
 public static List<SbGroup> Groups(SbCpuSample s,Dictionary<int,int> parents,double minShare) {
  var map=new Dictionary<string,SbGroup>();
  foreach(var pair in s.Points){
   int root=pair.Key;SbCpuPoint here=pair.Value,up;int parent;
   for(int i=0;i<32&&parents.TryGetValue(root,out parent)&&parent!=root&&s.Points.TryGetValue(parent,out up)&&up.Name==here.Name&&up.Birth<=here.Birth;i++){root=parent;here=up;}
   string key="group:"+here.Name+":"+root+":"+here.Birth;SbGroup g;
   if(!map.TryGetValue(key,out g))map[key]=g=new SbGroup{Key=key,Name=here.Name};
   if(pair.Value.Share>=minShare){g.Share+=pair.Value.Share;g.Ids.Add(pair.Key);}
  }
  var list=new List<SbGroup>(map.Values);
  foreach(var g in list)g.Ids.Sort((a,b)=>s.Points[b].Share.CompareTo(s.Points[a].Share));
  list.Sort((a,b)=>b.Share.CompareTo(a.Share));return list;
 }
 static long BirthOf(SbCpuSample s,int id){
  long b;if(s.Births.TryGetValue(id,out b))return b;
  try{using(var p=Process.GetProcessById(id))return p.StartTime.ToUniversalTime().Ticks;}catch{return 0;}
 }
 static bool Descends(SbCpuSample s,Dictionary<int,int> parents,int child,int ancestor){
  for(int i=0;i<64&&child>0;i++){
   if(child==ancestor)return true;
   int parent;if(!parents.TryGetValue(child,out parent)||parent<=0||parent==child)return false;
   long a=BirthOf(s,child),b=BirthOf(s,parent);if(a==0||b==0||b>a)return false;
   child=parent;
  }
  return false;
 }
 // True when the window in use belongs to one of these processes, their parents or their children.
 public static bool InFront(SbCpuSample s,Dictionary<int,int> parents,int[] ids,int active){
  foreach(int id in ids)if(id==active||Descends(s,parents,id,active)||Descends(s,parents,active,id))return true;
  return false;
 }
 public SbInstantGate InstantGroup(int[] ids,long[] births,double maxAge,double minimumEnd){
  SbCpuSample[] recent=After(0);var r=new SbInstantGate();var last=recent.Length==0?null:recent[recent.Length-1];
  if(last==null||!last.Valid||last.At<minimumEnd||sw.Elapsed.TotalSeconds-last.At>maxAge){r.Reason="stale-or-missing-sample";return r;}
  for(int i=0;i<ids.Length;i++){SbCpuPoint pt;if(last.Points.TryGetValue(ids[i],out pt)&&pt.Birth==births[i])r.Share+=pt.Share;}
  r.Cpu=last.Cpu;if(last.Cpu<75||r.Share<5)r.Reason="load-cooled";
  return r;
 }
 void Run(){
  ulong prevIdle=0, prevTotal=0;bool prevOk=false;double prevAt=0;long seq=0;
  var old=new Dictionary<int,SbCpuPoint>();
  while(!stop.WaitOne(seq==0?0:350)){
   if(injectGap>0 && seq==injectGap && stop.WaitOne(1650))break;
   ulong idle,kernel,user;bool ok=GetSystemTimes(out idle,out kernel,out user);
   double at=sw.Elapsed.TotalSeconds; ulong total=kernel+user;
   var sample=new SbCpuSample{Seq=++seq,At=at,Start=prevAt,Span=at-prevAt};
   ulong ds=total>prevTotal?total-prevTotal:0;
   if(ok && prevOk && sample.Span<=1.25 && ds>0 && idle>=prevIdle && idle-prevIdle<=ds){
    sample.Valid=true;sample.Cpu=fixture!=0?(renew && sample.Seq>=8 && sample.Seq<=14?64:90):100*(1-(double)(idle-prevIdle)/ds);
   }
   var current=new Dictionary<int,SbCpuPoint>();
   try{
    foreach(var p in Process.GetProcesses()){
     using(p){
      int id=p.Id,sid;
      if((fixture!=0 && id!=fixture) || !ProcessIdToSessionId(id,out sid) || sid!=session)continue;
      IntPtr h=OpenProcess(0x1000,false,id);
      if(h==IntPtr.Zero)continue;
      try{
       long birth,exit,pk,pu;
       if(!GetProcessTimes(h,out birth,out exit,out pk,out pu) || birth<=0 || exit!=0)continue;
       var point=new SbCpuPoint{Birth=DateTime.FromFileTimeUtc(birth).Ticks,Ticks=pk+pu,Name=p.ProcessName};
       sample.Births[id]=point.Birth;
       if(id==me || id==owner)continue;
       current[id]=point;
       SbCpuPoint prior;
       if(sample.Valid && old.TryGetValue(id,out prior) && prior.Birth==point.Birth && point.Ticks>=prior.Ticks && point.Ticks-prior.Ticks<=ds*1.05){
        point.Share=fixture!=0?15:Math.Min(100,100.0*(point.Ticks-prior.Ticks)/ds);
        sample.Points[id]=point;
       }
      }finally{CloseHandle(h);}
     }
    }
   }catch{sample.Valid=false;sample.Points.Clear();current.Clear();}
   if(sw.Elapsed.TotalSeconds-at>0.8) {sample.Valid=false;sample.Points.Clear();current.Clear();}
   old=current;prevIdle=idle;prevTotal=total;prevOk=ok && (current.Count>0 || fixture==0);prevAt=at;
   lock(gate){if(queue.Count==Capacity)queue.Dequeue();queue.Enqueue(sample);}
  }
 }
 public void Dispose(){stop.Set();if(t.Join(1200))stop.Dispose();}
}
public sealed class SbCpuLog : IDisposable {
 sealed class Item { public string File, Line; }
 readonly Queue<Item> queue = new Queue<Item>();
 readonly Thread writer;
 readonly int delay;
 bool closing;
 public SbCpuLog(int qaDelay) {
  delay=qaDelay;writer=new Thread(Run);writer.IsBackground=true;writer.Start();
 }
 public void Add(string file,string line) {
  lock(queue){
   if (queue.Count>=256) { if(file.EndsWith("samples.jsonl",StringComparison.Ordinal))return; queue.Dequeue(); }
   queue.Enqueue(new Item {File=file,Line=line}); Monitor.Pulse(queue);
  }
 }
 void Run(){
  bool delayed=false;
  while(true){
   Item i;lock(queue){while(queue.Count==0&&!closing)Monitor.Wait(queue);if(queue.Count==0)return;i=queue.Dequeue();}
   try {
    if(delay>0 && !delayed && i.File.EndsWith("samples.jsonl",StringComparison.Ordinal)){delayed=true;Thread.Sleep(delay);}
    if(i.File.EndsWith("samples.jsonl",StringComparison.Ordinal) && File.Exists(i.File) && new FileInfo(i.File).Length>=768*1024){
     string prev=Path.Combine(Path.GetDirectoryName(i.File),"samples.previous.jsonl");
     if(File.Exists(prev))File.Replace(i.File,prev,null);else File.Move(i.File,prev);
    }
    File.AppendAllText(i.File,i.Line+Environment.NewLine,new UTF8Encoding(false));
   }catch{ /* Logging must not suspend sampling or prevent rollback. */ }
  }
 }
 public void Dispose(){lock(queue){closing=true;Monitor.Pulse(queue);}writer.Join(1800);}
}