// 시험 전용. /define:QA로만 함께 컴파일한다. 배포하는 검수 도구에는 들어가지 않는다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Fake : World {
    public bool web,installed,sensor,open,startupOn,dirty,accept=true,pawnBox,pending,stage,same=true; public int pawn=1060; public string sha="AA"; public DateTime logon=DateTime.UtcNow.AddHours(-1);
    public Dictionary<string,string> data=new Dictionary<string,string>(),links=new Dictionary<string,string>{{"Desktop\\a.lnk","1"}};
    public override bool X64() {return true;} public override bool Elevated() {return false;} public override string Device() {return "모의 PC (시험 전용)";}
    public override List<string> Traces() {return dirty?new List<string>{@"C:\Users\user\AppData\Local\SwitchingBox.NightOptimization.v24"}:new List<string>();}
    public override List<string> Others() {return new List<string>();} public override bool SameSetup() {return same;} public override void CopyLog(string dir) {}
    public override bool Web() {return web;} public override int Pawn() {return pawn;} public override bool PawnRunning() {return pawn==0;} public override bool? PackageAbsent() {return pawn!=0;}
    public override bool Installed() {return installed;} public override bool Removed() {return !installed;} public override bool? StageAbsent() {return !stage;} public override bool SensorFolder() {return sensor;}
    public override bool Sensors() {return sensor;} public override bool AppOpen() {return open;} public override bool StartupOk() {return startupOn;} public override bool SetupRunning() {return false;}
    public override bool Notices() {return installed;} public override Dictionary<string,string> Data() {return new Dictionary<string,string>(data);} public override Dictionary<string,string> Links() {return new Dictionary<string,string>(links);}
    public override DateTime LogonUtc() {return logon;} public override string SetupSha() {return sha;} public override void OpenNotices() {}
    public override void OpenSetup() {web=true;installed=true;if(accept){pawn=0;sensor=true;}}
    public override void OpenRemoval() {installed=false;sensor=false;startupOn=false;if(pawnBox)pawn=pending?1072:1060;}
}
static class Qa {
    static int n; static void Ok(bool b,string what) { if(!b) throw new Exception("FAIL "+what); n++; }
    static void Before(Fake f,Step s) {
        f.accept=s.Id!="deny"; f.pawnBox=s.Id=="full"; if(s.Id=="app"){f.open=true;f.data["Reports\\r.json"]="7";} if(s.Id=="login") f.startupOn=true; if(s.Id=="keep"||s.Id=="full") f.open=false;
    }
    static Rec Walk(Fake f,Action<Fake,Step> after=null,Action<Fake,Step> before=null) {
        var r=new Rec{reviewer="모의"};
        for(int i=0;i<Rules.Plan(r).Length;i++) {
            var s=Rules.Plan(r)[i]; Before(f,s); if(before!=null) before(f,s); if(s.Act!=null) s.Act(f,r); if(s.Id=="login") f.logon=DateTime.UtcNow.AddMinutes(1); if(s.Id=="again") f.open=true;
            if(after!=null) after(f,s); Rules.Run(f,r,s); foreach(var q in s.Asks) r.human[q.Id]="yes"; r.step++; r=Rec.Load(r.Json());
        }
        return r;
    }
    static string[] Failed(Rec r) { var e=Rules.Evidence(r); return Rules.Keys.Where(k=>!Rules.Pass(e,k[0])).Select(k=>k[0]).ToArray(); }
    static void Only(Rec r,string want,string what) { var f=String.Join(",",Failed(r)); Ok(f==want,what+": "+f); }
    static void Write(Rec r,string p) { File.WriteAllText(p,new JavaScriptSerializer().Serialize(Rules.Evidence(r)),new UTF8Encoding(false)); }
    static void Refused(Action a,string what) { bool s=false; try { a(); } catch(Stop) { s=true; } Ok(s,what); }
    public static int Run(string[] a) {
        string dir=a[1]; Directory.CreateDirectory(dir);
        try { if(a[0]=="--logic") Logic(dir,a[2]); else if(a[0]=="--probe") Probe(dir); else Render(dir); return 0; } catch(Exception e) { File.WriteAllText(Path.Combine(dir,"qa.txt"),"FAIL "+e,Encoding.UTF8); return 1; }
    }
    static void Logic(string dir,string sha) {
        var good=Walk(new Fake{sha=sha}); Only(good,"","all pass"); Write(good,Path.Combine(dir,"good.json"));
        // Every single answer and probe has to matter.
        foreach(var id in good.human.Keys.ToArray()) foreach(var v in new[]{"no","unseen"}) { var r=Rec.Load(good.Json()); r.human[id]=v; Ok(Failed(r).Length>0,"answer ignored "+id); }
        foreach(var id in good.auto.Keys.ToArray()) {
            if(id=="prep.web"||id=="prep.setup") continue;
            foreach(var v in new[]{"no","unknown"}) { var r=Rec.Load(good.Json()); r.auto[id]=v; if(id=="full.pawn") r.facts["full.service"]="1072"; Ok(Failed(r).Length>0,"probe ignored "+id); }
        }
        var web=Walk(new Fake{sha=sha,web=true}); Only(web,"webviewMissingAutoReady","WebView2 already there"); Write(web,Path.Combine(dir,"web.json"));
        var pend=Walk(new Fake{sha=sha,pending=true}); Only(pend,"pawnioOptInRemoval","1072 is not removed"); Write(pend,Path.Combine(dir,"pending.json"));
        Only(Walk(new Fake(),null,(f,s)=>{if(s.Id=="deny")f.accept=true;}),"officialDriverMissingAutoReady,adminDeniedNoFalseSuccess,trayLoginAndRemoval".Replace(",trayLoginAndRemoval",""),"approval given in the denial test");
        Only(Walk(new Fake(),(f,s)=>{if(s.Id=="keep")f.data.Clear();}),"reinstallAfterProfileOnly,priorSettingsAndReportsPreserved","lost reports");
        Only(Walk(new Fake(),(f,s)=>{if(s.Id=="full")f.links["Desktop\\a.lnk"]="2";}),"priorSettingsAndReportsPreserved","changed shortcut");
        Only(Walk(new Fake(),(f,s)=>{if(s.Id=="keep")f.pawn=1060;}),"existingDriverSafelyRefreshed,pawnioUncheckedPreserved","shared driver removed");
        Only(Walk(new Fake(),(f,s)=>{f.stage=s.Id=="install";}),"protectedComponentStageAbsentAfterInstall","stage left");
        Only(Walk(new Fake(),(f,s)=>{if(s.Id=="login")f.logon=DateTime.UtcNow.AddHours(-1);}),"trayLoginAndRemoval","no new login");
        var x=new Fake(); var rr=new Rec(); Rules.Run(x,rr,Rules.Steps[0]); rr.step=1; x.sha="BB"; Refused(()=>Rules.Steps[1].Act(x,rr),"changed installer"); Refused(()=>Rules.Run(x,rr,Rules.Steps[1]),"probe before action");
        x=new Fake{installed=true,open=true}; Refused(()=>Rules.Steps[6].Act(x,new Rec()),"removal while open"); Ok(x.installed,"removal opened");
        Ok(Failed(new Rec()).Length==Rules.Keys.Length,"empty record passes nothing");
        // After an installation: everything but the state before it can be confirmed.
        const string limit="cleanWindowsX64,webviewMissingAutoReady"; Func<Fake> had=()=>new Fake{sha=sha,web=true,installed=true,sensor=true,open=true,dirty=true,pawn=0};
        var end=had(); var af=Walk(end); Only(af,limit,"after installation"); Ok(end.installed&&end.pawn==0,"left installed"); Ok(af.F("mode")=="after"&&af.F("webBefore")=="unknown","after facts"); Write(af,Path.Combine(dir,"after.json"));
        Ok(Rules.Steps.SelectMany(s=>s.Asks).Select(q=>q.Id).OrderBy(q=>q).SequenceEqual(Rules.Plan(af).SelectMany(s=>s.Asks).Select(q=>q.Id).OrderBy(q=>q)),"same questions");
        foreach(var id in af.human.Keys.ToArray()) foreach(var v in new[]{"no","unseen"}) { var r=Rec.Load(af.Json()); r.human[id]=v; Ok(Failed(r).Length>2,"after answer ignored "+id); }
        foreach(var id in af.auto.Keys.ToArray()) {
            if(id.StartsWith("prep.")&&id!="prep.user"||id=="install.web") continue; // install.web only feeds the WebView2 item, which stays unconfirmed here
            foreach(var v in new[]{"no","unknown"}) { var r=Rec.Load(af.Json()); r.auto[id]=v; if(id=="full.pawn") r.facts["full.service"]="1072"; Ok(Failed(r).Length>2,"after probe ignored "+id); }
        }
        Only(Walk(had(),(f,s)=>{if(s.Id=="keep")f.data.Clear();}),limit.Replace(",",",reinstallAfterProfileOnly,").Replace("cleanWindowsX64,reinstallAfterProfileOnly,webviewMissingAutoReady","cleanWindowsX64,webviewMissingAutoReady,reinstallAfterProfileOnly,priorSettingsAndReportsPreserved"),"after: lost reports");
        Only(Walk(had(),null,(f,s)=>{if(s.Id=="deny")f.accept=true;}),"cleanWindowsX64,webviewMissingAutoReady,officialDriverMissingAutoReady,adminDeniedNoFalseSuccess","after: approval given in the denial test");
        var other=had(); other.same=false; Ok(Rules.Run(other,new Rec(),Rules.Steps[0]).Any(c=>!c.Info&&c.Ok!=true),"other installer blocked");
        var trace=new Fake{dirty=true}; Ok(Rules.Run(trace,new Rec(),Rules.Steps[0]).Any(c=>!c.Info&&c.Ok!=true),"old traces blocked");
        // Mode follows the PC while the first step is still open.
        var sw=new Rec(); Rules.Run(had(),sw,Rules.Steps[0]); Rules.Run(new Fake(),sw,Rules.Steps[0]); Ok(!Rules.After(sw)&&sw.A("prep.clean")&&!sw.auto.ContainsKey("prep.same"),"back to new"); Rules.Run(had(),sw,Rules.Steps[0]); Ok(Rules.After(sw)&&!sw.auto.ContainsKey("prep.clean"),"back to after");
        File.WriteAllText(Path.Combine(dir,"qa.txt"),"PASS "+n+" checks",Encoding.UTF8);
    }
    // Reads this PC only. Nothing is opened or changed.
    static void Probe(string dir) {
        var w=new World(); string data; try { data=w.Data().Count.ToString(); } catch(IOException) { data="locked by the running app"; } var l=new List<string>{ "x64="+w.X64(),"elevated="+w.Elevated(),"device="+w.Device(),"traces="+w.Traces().Count,"web="+w.Web(),"pawn="+w.Pawn(),"running="+w.PawnRunning(),"packageAbsent="+w.PackageAbsent(),"installed="+w.Installed(),"stageAbsent="+w.StageAbsent(),"sensorFolder="+w.SensorFolder(),"sensors="+w.Sensors(),"appOpen="+w.AppOpen(),"startupOk="+w.StartupOk(),"setupRunning="+w.SetupRunning(),"notices="+w.Notices(),"data="+data,"links="+w.Links().Count,"others="+w.Others().Count,"sameSetup="+w.SameSetup(),"logon="+w.LogonUtc().ToString("o"),"setupSha="+w.SetupSha() };
        File.WriteAllLines(Path.Combine(dir,"qa.txt"),l,Encoding.UTF8);
    }
    static void Shot(string dir,string name,Rec r,Fake f,Action<Screen> go) {
        using(var s=new Screen(f,Path.Combine(dir,"rec-"+name),r)) {
            s.StartPosition=FormStartPosition.Manual; s.Location=new Point(-6000,0); s.ShowInTaskbar=false; s.Show(); if(go!=null) go(s);
            var end=DateTime.UtcNow.AddMilliseconds(700); while(DateTime.UtcNow<end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
            using(var b=new Bitmap(s.Width,s.Height)) { s.DrawToBitmap(b,new Rectangle(0,0,s.Width,s.Height)); b.Save(Path.Combine(dir,name+".png")); }
            foreach(var p in s.Controls.OfType<FlowLayoutPanel>()) File.AppendAllText(Path.Combine(dir,"layout.txt"),name+" scrollV="+p.VerticalScroll.Visible+" scrollH="+p.HorizontalScroll.Visible+" body="+p.DisplayRectangle.Height+"/"+p.ClientSize.Height+"\r\n");
        }
    }
    static void Click(Screen s,string text) { Find(s).OfType<Button>().Single(b=>b.Text==text).PerformClick(); }
    static IEnumerable<Control> Find(Control c) { foreach(Control k in c.Controls) { yield return k; foreach(var z in Find(k)) yield return z; } }
    static void Render(string dir) {
        Shot(dir,"0-start",new Rec(),new Fake(),null); Shot(dir,"0-ok",new Rec{reviewer="검수자"},new Fake{web=true},s=>Click(s,"자동 확인")); Shot(dir,"0-blocked",new Rec{reviewer="검수자"},new Fake{dirty=true,pawn=0},s=>Click(s,"자동 확인"));
        Func<Fake> had=()=>new Fake{web=true,installed=true,sensor=true,open=true,dirty=true,pawn=0};
        Shot(dir,"a0-after",new Rec{reviewer="검수자"},had(),s=>Click(s,"자동 확인")); var no=had(); no.same=false; Shot(dir,"a0-other",new Rec{reviewer="검수자"},no,s=>Click(s,"자동 확인"));
        var ar=new Rec{reviewer="검수자",setupSha256="AA",step=8}; ar.facts["mode"]="after"; Shot(dir,"a8-install",ar,new Fake{web=true},null);
        ar=new Rec{reviewer="검수자",setupSha256="AA",step=1}; ar.facts["mode"]="after"; var off=had(); off.open=false; Shot(dir,"a1-app",ar,off,s=>{Click(s,"고지 파일 열기");Click(s,"자동 확인");});
        Shot(dir,"a9-result",Walk(had()),had(),null);
        for(int i=1;i<Rules.Steps.Length;i++) {
            var f=new Fake{installed=true,sensor=true,pawn=0,startupOn=true,open=Rules.Steps[i].Id=="app"||Rules.Steps[i].Id=="login"}; f.data["a"]="1"; Before(f,Rules.Steps[i]); if(i==1||i==3) { f.installed=false; f.pawn=1060; f.sensor=false; }
            var r=new Rec{reviewer="검수자",setupSha256="AA",step=i}; var b=Rules.Steps[i].Button; Shot(dir,i+"-"+Rules.Steps[i].Id,r,f,s=>{ Click(s,b); if(Rules.Steps[i].Id=="login") f.logon=DateTime.UtcNow.AddMinutes(1); if(Rules.Steps[i].Id=="again") f.open=true; Click(s,"자동 확인"); });
        }
        Shot(dir,"9-result",Walk(new Fake{web=true}),new Fake(),null);
        File.WriteAllText(Path.Combine(dir,"qa.txt"),"RENDERED",Encoding.UTF8);
    }
}
