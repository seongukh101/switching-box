using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

// Independent restore guard. It checks the targets by itself, reports ready, and puts the priorities back
// if the engine disappears or overruns. It never lowers a priority. No window, no service, no network.
static class OwlRestoreGuard {
 static void Publish(string path,string text){File.WriteAllText(path+".tmp",text);File.Move(path+".tmp",path);}
 static int Main(string[] args){
  if(args.Length!=2)return 2;
  string status=args[1],done=status+".done";
  Process parent=null;
  using(var set=new SbYieldSet()){
   try{
    string[] lines=File.ReadAllLines(args[0]);string[] head=lines[0].Split('\t');
    parent=Process.GetProcessById(int.Parse(head[0]));
    if(parent.StartTime.ToUniversalTime().Ticks!=long.Parse(head[1]))return 3;
    int max=Math.Max(1000,Math.Min(120000,int.Parse(head[2])));
    for(int i=1;i<lines.Length;i++){string[] t=lines[i].Split('\t');if(t.Length==3)set.Add(int.Parse(t[0]),long.Parse(t[1]),t[2]);}
    if(set.Members.Count==0){Publish(status,"owner-unverified");return 4;}
    set.Adopt();
    Publish(status,"ready\n"+string.Join("\n",Array.ConvertAll(set.Ids(),x=>x.ToString())));
    var watch=Stopwatch.StartNew();
    while(!parent.WaitForExit(100)&&watch.ElapsedMilliseconds<max)if(File.Exists(done))return 0;
    if(File.Exists(done))return 0;
    set.Restore();
    Publish(status+".backup","ok "+set.Restored+" "+set.Children);return 0;
   }catch(Exception e){try{Publish(status+".failed",e.GetType().Name);}catch{}return 5;}
   finally{if(parent!=null)parent.Dispose();}
  }
 }
}
