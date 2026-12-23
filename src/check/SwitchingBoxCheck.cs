// 스위칭 박스 새 PC 검수 도구. 사람은 눈으로 본 것만 답하고, 나머지는 읽기만 해서 확인한다.
// 결과는 .codex/hooks/Test-SwitchingBoxRelease.ps1이 읽는 기록 파일로 저장한다. 확인하지 못한 항목은 통과로 적지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("스위칭 박스 v24 새 PC 검수")]
[assembly: AssemblyVersion("1.2.0.0")]

public class Rec {
    public string setupSha256, reviewer, device, startedUtc;
    public int step;
    public Dictionary<string,string> human=new Dictionary<string,string>();   // yes, no, unseen
    public Dictionary<string,string> auto=new Dictionary<string,string>();    // yes, no, unknown
    public Dictionary<string,string> facts=new Dictionary<string,string>();
    public Dictionary<string,string> links=new Dictionary<string,string>();
    public Dictionary<string,string> data=new Dictionary<string,string>();
    public bool H(string id) { string v; return human.TryGetValue(id,out v)&&v=="yes"; }
    public bool A(string id) { string v; return auto.TryGetValue(id,out v)&&v=="yes"; }
    public string F(string id) { string v; return facts.TryGetValue(id,out v)?v:null; }
    public string Json() { return new JavaScriptSerializer { MaxJsonLength=32000000 }.Serialize(this); }
    public static Rec Load(string s) { return new JavaScriptSerializer { MaxJsonLength=32000000 }.Deserialize<Rec>(s); }
}
class Check { public string Id,Label,Bad; public bool? Ok; public bool Info; }
class Ask { public string Id,Text; public Ask(string id,string text){Id=id;Text=text;} }
class Step {
    public string Id,Title,Text,Button;
    public Ask[] Asks=new Ask[0];
    public Action<World,Rec> Act;
    public Func<World,Rec,List<Check>> Probe;
}

// Read-only view of this PC. The only things it starts are the installer, its own uninstaller and notice files.
class World {
    public const string Id="SwitchingBox.NightOptimization.Installer.v24", App="스위칭 박스 v24", Launcher="OwlDashboard.Launcher.exe", Maint="SwitchingBoxMaintenance.exe";
    static string Dir(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    readonly string local=Dir(Environment.SpecialFolder.LocalApplicationData), menu=Dir(Environment.SpecialFolder.Programs),
        desk=Dir(Environment.SpecialFolder.DesktopDirectory), startup=Dir(Environment.SpecialFolder.Startup),
        pf=Dir(Environment.SpecialFolder.ProgramFiles), win=Dir(Environment.SpecialFolder.Windows);
    string Root { get { return Path.Combine(local,Id); } }
    string DataDir { get { return Path.Combine(local,"SwitchingBox.NightOptimization.v24"); } }
    string Uninstall { get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall"; } }
    string StartupLink { get { return Path.Combine(startup,"Switching Box - Night Optimization v20.lnk"); } }
    public static string SetupPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SwitchingBoxSetup.exe"); } }

    public virtual bool X64() { return Environment.Is64BitOperatingSystem && Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")=="AMD64"; }
    public virtual bool Elevated() { using(var id=WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }
    public virtual string Device() {
        string maker="",model="",cpu="",build="";
        using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) if(k!=null) { maker=k.GetValue("SystemManufacturer") as string; model=k.GetValue("SystemProductName") as string; }
        using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if(k!=null) cpu=k.GetValue("ProcessorNameString") as string;
        using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if(k!=null) build=k.GetValue("CurrentBuildNumber")+"."+k.GetValue("UBR");
        return ((maker+" "+model).Trim()+" / "+(cpu??"").Trim()+" / Windows build "+build);
    }
    public virtual List<string> Traces() {
        var found=new List<string>();
        foreach(var p in new[]{local,pf}) foreach(var d in Directory.GetDirectories(p,"SwitchingBox*")) found.Add(d);
        foreach(var p in new[]{menu,desk,startup}) foreach(var f in Directory.GetFiles(p,"*.lnk")) {
            var n=Path.GetFileName(f); if(n.StartsWith("스위칭 박스")||n.StartsWith("Switching Box")) found.Add(f);
        }
        using(var k=Registry.CurrentUser.OpenSubKey(Uninstall)) if(k!=null) foreach(var n in k.GetSubKeyNames()) if(n.StartsWith("SwitchingBox")) found.Add("설치 기록: "+n);
        return found;
    }
    // Everything that this v24 installation does not explain, such as an older version.
    public virtual List<string> Others() {
        string sensor=SensorDir; return Traces().Where(t=>!new[]{Root,DataDir,sensor,"설치 기록: "+Id}.Contains(t,StringComparer.OrdinalIgnoreCase)&&!(t.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&OwnLink(t))).ToList();
    }
    bool OwnLink(string f) {
        var n=Path.GetFileName(f); if(!n.StartsWith("스위칭 박스")&&!n.StartsWith("Switching Box")) return false;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l=shell.CreateShortcut(f);
        return ((string)l.TargetPath).StartsWith(Root+"\\",StringComparison.OrdinalIgnoreCase);
    }
    // The installer copies itself next to the app, so the installed copy shows which file was used.
    public virtual bool SameSetup() { var p=Path.Combine(Root,Maint); return File.Exists(p)&&File.Exists(SetupPath)&&Hash(p)==Hash(SetupPath); }
    public virtual bool Web() {
        foreach(var h in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser}) foreach(var v in new[]{RegistryView.Registry64,RegistryView.Registry32})
        using(var b=RegistryKey.OpenBaseKey(h,v)) using(var k=b.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}")) {
            Version ver; if(k!=null&&Version.TryParse(k.GetValue("pv") as string,out ver)&&ver.Major>0) return true;
        }
        return false;
    }
    [DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr OpenSCManager(string m,string d,uint a);
    [DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr OpenService(IntPtr m,string n,uint a);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct Status { public int Type,State,Accepted,Win32,Specific,CheckPoint,Wait; }
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool QueryServiceStatus(IntPtr h,out Status s);
    static int Service(out int state) {
        state=0; var m=OpenSCManager(null,null,1); if(m==IntPtr.Zero) return Marshal.GetLastWin32Error();
        try {
            var s=OpenService(m,"PawnIO",4); if(s==IntPtr.Zero) return Marshal.GetLastWin32Error();
            try { Status q; if(!QueryServiceStatus(s,out q)) return Marshal.GetLastWin32Error(); state=q.State; } finally { CloseServiceHandle(s); }
        } finally { CloseServiceHandle(m); }
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) if(k!=null&&Convert.ToInt32(k.GetValue("DeleteFlag",0))!=0) return 1072;
        return 0;
    }
    // 0 registered, 1060 absent, 1072 waiting for a restart. Never treat the last two as the same.
    public virtual int Pawn() { int s; return Service(out s); }
    public virtual bool PawnRunning() { int s; return Service(out s)==0&&s==4; }
    public virtual bool? PackageAbsent() {
        try {
            if(File.Exists(Path.Combine(win,@"System32\drivers\PawnIO.sys"))) return false;
            if(Directory.GetDirectories(Path.Combine(win,@"System32\DriverStore\FileRepository"),"pawnio.inf_*").Length>0) return false;
            foreach(var f in Directory.GetFiles(Path.Combine(win,"INF"),"oem*.inf")) if(File.ReadAllText(f).IndexOf("PawnIO.cat",StringComparison.OrdinalIgnoreCase)>=0) return false;
            return true;
        } catch(IOException) {return null;} catch(UnauthorizedAccessException) {return null;}
    }
    bool Key() { using(var k=Registry.CurrentUser.OpenSubKey(Uninstall+"\\"+Id)) return k!=null; }
    string[] Parts { get { return new[]{Path.Combine(Root,Launcher),Path.Combine(Root,Maint),Path.Combine(Root,Id),Path.Combine(menu,App+".lnk"),Path.Combine(menu,App+" 제거.lnk")}; } }
    public virtual bool Installed() { return Key()&&Parts.All(File.Exists); }
    public virtual bool Removed() { return !Key()&&!Parts.Any(File.Exists)&&!File.Exists(StartupLink); }
    public virtual bool? StageAbsent() { try { return Directory.GetDirectories(pf,"SwitchingBox.ComponentStage-*").Length==0; } catch(IOException) {return null;} catch(UnauthorizedAccessException) {return null;} }
    string SensorDir { get { using(var id=WindowsIdentity.GetCurrent()) return Path.Combine(pf,"SwitchingBox.FullPilotSensor.v18-"+id.User.Value); } }
    public virtual bool SensorFolder() { return Directory.Exists(SensorDir); }
    bool Sample(out string ts) {
        ts=null; var f=new FileInfo(Path.Combine(SensorDir,"Sensor.json"));
        try {
            if(!f.Exists||f.Length>4096||(DateTime.UtcNow-f.LastWriteTimeUtc).TotalSeconds>8) return false;
            string s; using(var r=new StreamReader(new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))) s=r.ReadToEnd();
            var m=Regex.Match(s,"\"ts\"\\s*:\\s*([0-9]+)"); if(!m.Success) return false; ts=m.Groups[1].Value;
            return Regex.IsMatch(s,"\"temp\"\\s*:\\s*[0-9]")&&Regex.IsMatch(s,"\"clockMHz\"\\s*:\\s*[0-9]");
        } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
    }
    // Two different samples that both hold temperature and clock.
    public virtual bool Sensors() {
        string first=null; var end=DateTime.UtcNow.AddSeconds(12);
        while(DateTime.UtcNow<end) { string t; if(Sample(out t)) { if(first==null) first=t; else if(t!=first) return true; } Thread.Sleep(700); }
        return false;
    }
    public virtual bool AppOpen() {
        var p=Path.Combine(Root,@"WebView2\Microsoft.Web.WebView2.Core.dll"); if(!File.Exists(p)) return false;
        try { using(File.Open(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) return false; } catch(IOException) {return true;} catch(UnauthorizedAccessException) {return true;}
    }
    public virtual bool StartupOk() {
        if(!File.Exists(StartupLink)) return false;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l=shell.CreateShortcut(StartupLink);
        return String.Equals((string)l.TargetPath,Path.Combine(Root,Launcher),StringComparison.OrdinalIgnoreCase)&&(string)l.Arguments=="--startup";
    }
    public virtual bool SetupRunning() {
        int n=0; foreach(var name in new[]{"SwitchingBoxSetup","SwitchingBoxMaintenance"}) foreach(var p in Process.GetProcessesByName(name)) { n++; p.Dispose(); }
        return n>0;
    }
    string[] NoticeFiles { get { return new[]{@"SensorSetup\THIRD-PARTY-NOTICES.txt",@"SensorSetup\LibreHardwareMonitor-LICENSE.txt",@"WebView2\LICENSE.txt",@"WebView2\NOTICE.txt"}.Select(x=>Path.Combine(Root,x)).ToArray(); } }
    public virtual bool Notices() { return NoticeFiles.All(f=>File.Exists(f)&&new FileInfo(f).Length>200); }
    static string Hash(string p) {
        using(var h=System.Security.Cryptography.SHA256.Create()) using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    public virtual Dictionary<string,string> Data() {
        var d=new Dictionary<string,string>(); if(!Directory.Exists(DataDir)) return d;
        foreach(var f in Directory.GetFiles(DataDir,"*",SearchOption.AllDirectories)) d[f.Substring(DataDir.Length+1)]=Hash(f);
        return d;
    }
    public virtual Dictionary<string,string> Links() {
        var d=new Dictionary<string,string>(); foreach(var p in new[]{desk,startup}) foreach(var f in Directory.GetFiles(p,"*.lnk")) if(!OwnLink(f)) d[Path.GetFileName(p)+"\\"+Path.GetFileName(f)]=Hash(f);
        return d;
    }
    public virtual DateTime LogonUtc() {
        int me; using(var c=Process.GetCurrentProcess()) me=c.SessionId; var first=DateTime.MaxValue;
        foreach(var p in Process.GetProcessesByName("explorer")) using(p) { try { if(p.SessionId==me&&p.StartTime.ToUniversalTime()<first) first=p.StartTime.ToUniversalTime(); } catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {} }
        return first==DateTime.MaxValue?DateTime.MinValue:first;
    }
    // The installer writes this log itself. Without it a failed step cannot be explained later.
    public virtual void CopyLog(string dir) { var p=Path.Combine(local,"SwitchingBox-Setup-v24.log"); if(File.Exists(p)) File.Copy(p,Path.Combine(dir,"설치 프로그램 기록.txt"),true); }
    public virtual string SetupSha() { return File.Exists(SetupPath)?Hash(SetupPath):null; }
    public virtual void OpenSetup() { using(Process.Start(new ProcessStartInfo(SetupPath) { UseShellExecute=true })) {} }
    public virtual void OpenRemoval() { using(Process.Start(new ProcessStartInfo(Path.Combine(menu,App+" 제거.lnk")) { UseShellExecute=true })) {} }
    public virtual void OpenNotices() { foreach(var f in NoticeFiles) using(Process.Start(new ProcessStartInfo("notepad.exe","\""+f+"\"") { UseShellExecute=false })) {} }
}

class Stop : Exception { public Stop(string m):base(m){} }

static class Rules {
    static Check C(string id,string label,bool? ok) { return new Check{Id=id,Label=label,Ok=ok}; }
    static Check C(string id,string label,string bad,bool? ok) { return new Check{Id=id,Label=label,Bad=bad,Ok=ok}; }
    static Check Note(string id,string label) { return new Check{Id=id,Label=label,Ok=true,Info=true}; }
    static bool Kept(Dictionary<string,string> before,Dictionary<string,string> now) { string v; return before.All(x=>now.TryGetValue(x.Key,out v)&&v==x.Value); }
    static void Setup(World w,Rec r,string step) {
        if(w.SetupSha()!=r.setupSha256) throw new Stop("처음 검수한 설치 파일과 달라요. 같은 파일로 검수해야 해요.");
        if(w.SetupRunning()) throw new Stop("설치 또는 제거 창이 이미 열려 있어요. 그 창을 먼저 끝내 주세요.");
        if(r.F(step+".pawnBefore")==null) {
            r.facts[step+".pawnBefore"]=w.Pawn().ToString();
            r.facts[step+".dataOnly"]=(w.Removed()&&w.Data().Count>0)?"yes":"no";
        }
        w.OpenSetup(); r.facts[step+".opened"]="yes";
    }
    static void Remove(World w,Rec r,string step) {
        if(w.SetupRunning()) throw new Stop("설치 또는 제거 창이 이미 열려 있어요. 그 창을 먼저 끝내 주세요.");
        if(!w.Installed()) throw new Stop("설치된 앱을 찾지 못했어요. 이미 제거했다면 자동 확인을 눌러 주세요.");
        if(w.AppOpen()) throw new Stop("스위칭 박스가 켜져 있어요. 트레이의 부엉이 아이콘에서 완전히 종료한 뒤 다시 눌러 주세요.");
        if(step!="undo") {
            try { r.data=w.Data(); } catch(IOException) { throw new Stop("앱이 아직 정리 중이에요. 10초쯤 뒤에 다시 눌러 주세요."); }
            r.facts[step+".dataCount"]=r.data.Count.ToString();
        }
        w.OpenRemoval(); r.facts[step+".opened"]="yes";
    }
    static List<Check> InstallChecks(World w,bool sensors) {
        var l=new List<Check>{ C("closed","설치 창이 닫혔어요",!w.SetupRunning()), C("installed","앱과 시작 메뉴 등록을 확인했어요",w.Installed()), C("stage","설치용 임시 폴더가 남지 않았어요",w.StageAbsent()) };
        if(sensors) { l.Add(C("pawn","PawnIO 드라이버가 동작 중이에요",w.PawnRunning())); l.Add(C("sensor","새 온도와 클럭 값이 들어와요",w.Sensors())); }
        return l;
    }
    static List<Check> RemoveChecks(World w,Rec r) {
        return new List<Check>{ C("closed","제거 창이 닫혔어요",!w.SetupRunning()), C("removed","앱, 바로가기, 자동 시작이 없어졌어요",w.Removed()),
            C("sensorGone","스위칭 박스 센서 폴더가 없어졌어요",!w.SensorFolder()), C("stage","제거용 임시 폴더가 남지 않았어요",w.StageAbsent()),
            C("data","보고서와 개인 설정이 그대로예요",r.data.Count>0&&Kept(r.data,w.Data())), C("links","원래 있던 바로가기가 그대로예요",Kept(r.links,w.Links())) };
    }
    public static readonly Step[] Steps={
        new Step{Id="prep",Title="시작 전 확인",Text="아직 설치하지 않았다면 설치 파일보다 이 도구를 먼저 열어 주세요. 이미 설치했다면 \"설치 후 점검\"으로 진행해요.\r\n\r\n이 도구는 PC 상태를 읽기만 하고, 결과를 이 폴더에만 저장해요. 인터넷으로 보내지 않아요.\r\n\r\n검수하는 분의 이름이나 별명을 적고 자동 확인을 눌러 주세요. 중간에 Windows를 한 번 다시 시작하니, 작업하던 문서는 먼저 저장해 주세요.",
            Probe=(w,r)=>{
                string sha=w.SetupSha(); var traces=w.Traces(); bool web=w.Web(); int pawn=w.Pawn();
                r.facts["traces"]=String.Join("\n",traces); if(r.step==0) { r.setupSha256=sha; r.device=w.Device(); r.facts["webBefore"]=web?"yes":"no"; r.links=w.Links(); r.startedUtc=DateTime.UtcNow.ToString("o"); }
                var l=new List<Check>{ C("setup","설치 파일이 같은 폴더에 있어요","설치 파일이 같은 폴더에 없어요",sha!=null), C("x64","64비트(x64) Windows예요","64비트(x64) Windows가 아니에요",w.X64()), C("user","관리자 권한 없이 실행했어요","관리자 권한으로 실행했어요. 그냥 더블클릭해서 열어 주세요",!w.Elevated()) };
                bool after=w.Installed(); r.facts["mode"]=after?"after":"new";
                if(after) {
                    // What this PC looked like before the installation can no longer be read, so it is never recorded as confirmed.
                    if(r.step==0) r.facts["webBefore"]="unknown"; foreach(var k in new[]{"clean","nopawn","web"}) r.auto.Remove("prep."+k);
                    l.Add(C("same","설치된 앱이 이 ZIP의 설치 파일로 설치한 것이에요","설치된 앱이 이 ZIP의 설치 파일과 다른 파일로 설치됐어요. 앱을 종료하고 이 폴더의 SwitchingBoxSetup.exe를 열어 \"제거\"한 뒤, 같은 파일을 한 번 더 열어 설치해 주세요",w.SameSetup()));
                    l.Add(Note("mode","이미 설치되어 있어서 \"설치 후 점검\"으로 진행해요. 처음 설치하는 PC였는지는 확인할 수 없어 미검증으로 남겨요"));
                    l.Add(Note("plan","점검하는 동안 앱과 PawnIO 드라이버를 제거했다가 다시 설치해요. 마지막에는 설치된 상태로 남아요. PawnIO를 쓰는 다른 프로그램이 있다면 진행하지 마세요"));
                    var others=w.Others(); r.facts["others"]=others.Count.ToString(); if(others.Count>0) l.Add(Note("others","스위칭 박스의 다른 버전 흔적도 "+others.Count+"개 있어요. 드라이버를 제거하는 동안 그 버전의 온도 표시도 멈춰요"));
                    return l;
                }
                r.auto.Remove("prep.same");
                l.AddRange(new[]{ C("clean","스위칭 박스를 설치한 적이 없는 PC예요","스위칭 박스의 이전 흔적이 있어요",traces.Count==0), C("nopawn","PawnIO 드라이버가 없는 PC예요","PawnIO 드라이버가 이미 있어요",pawn==1060&&w.PackageAbsent()==true),
                    new Check{Id="web",Label=web?"참고: WebView2가 이미 있어요. 없는 PC에서의 자동 설치는 확인할 수 없어요":"참고: WebView2가 없어요. 자동 설치까지 확인할 수 있어요",Ok=!web,Info=true} }); return l;
            }},
        new Step{Id="deny",Title="관리자 승인을 거절해 보기",Button="설치 프로그램 열기",Text="설치 프로그램을 열고 \"설치\"를 눌러 주세요. Windows가 관리자 승인을 물으면 이번에는 일부러 \"아니요\"를 눌러요.\r\n\r\n파란 \"Windows의 PC 보호\" 창이 먼저 뜨면, 이 파일을 직접 받은 것이 맞는지 확인하고 추가 정보 → 실행을 눌러 주세요.",
            Act=(w,r)=>Setup(w,r,"deny"), Asks=new[]{new Ask("deny_notice","승인을 거절하니, 온도·클럭 연결은 보류됐다고 알려줬나요?")},
            Probe=(w,r)=>{ var l=InstallChecks(w,false); l.Add(C("pawn","드라이버를 설치하지 않았어요",w.Pawn()==1060)); l.Add(C("sensor","센서도 등록하지 않았어요",!w.SensorFolder())); return l; }},
        new Step{Id="undo",Title="방금 설치한 앱 지우기",Button="제거 프로그램 열기",Text="다음 시험을 위해 지워요. 앱은 아직 열지 마세요.\r\n\r\n제거 프로그램에서 \"제거\"를 누르고, 관리자 승인에는 \"예\"를 눌러 주세요.",
            Act=(w,r)=>Remove(w,r,"undo"), Probe=(w,r)=>RemoveChecks(w,r).Where(c=>c.Id!="data").ToList()},
        new Step{Id="install",Title="처음 설치하기",Button="설치 프로그램 열기",Text="이번에는 끝까지 설치해요. \"설치\"를 누르고 관리자 승인에 \"예\"를 눌러 주세요. 설치 창은 직접 닫지 말고 기다려 주세요.",
            Act=(w,r)=>Setup(w,r,"install"), Asks=new[]{new Ask("inst_auto","설치가 끝나자 창이 저절로 닫혔나요?"),new Ask("inst_manual","명령어를 입력하거나 다른 프로그램을 따로 설치하지 않고 끝났나요?")},
            Probe=(w,r)=>{ var l=InstallChecks(w,true); l.Add(C("web","화면용 WebView2가 준비됐어요",w.Web())); return l; }},
        new Step{Id="app",Title="앱 열어 보기",Button="고지 파일 열기",Text="시작 메뉴에서 \"스위칭 박스 v24\"를 열어 주세요. 온도와 MHz 숫자를 10초쯤 지켜봐 주세요.\r\n\r\n그다음 고지 파일 열기를 눌러, 앱에 들어 있는 외부 프로그램의 라이선스 글 4개를 확인해 주세요.",
            Act=(w,r)=>{ if(!w.Notices()) throw new Stop("고지 파일을 찾지 못했어요."); w.OpenNotices(); r.facts["app.opened"]="yes"; },
            Asks=new[]{new Ask("app_open","시작 메뉴에서 누르자 오류 없이 앱이 바로 열렸나요?"),new Ask("app_temp","화면에 온도와 MHz 숫자가 보이고 값이 바뀌나요?"),new Ask("app_console","설치하고 여는 동안 검은 창이나 \"파일 사용 중\" 오류가 없었나요?"),new Ask("app_notice","고지 파일 4개에 읽을 수 있는 내용이 들어 있나요?")},
            Probe=(w,r)=>new List<Check>{ C("open","앱이 켜져 있어요",w.AppOpen()), C("sensor","새 온도와 클럭 값이 들어와요",w.Sensors()), C("notices","고지 파일 4개가 있어요",w.Notices()) }},
        new Step{Id="login",Title="트레이와 로그인 시작",Button="다시 시작할 준비 확인",Text="1. 앱에서 \"Windows 시작 시 함께 실행\"을 켜요.\r\n2. 앱 창을 닫아 트레이로 보내고, 부엉이 아이콘으로 다시 열어 봐요.\r\n3. 아래 준비 확인을 누른 뒤 Windows를 다시 시작해요.\r\n4. 로그인하면 앱은 열지 말고, 이 도구만 다시 열어 이어서 해요.",
            Act=(w,r)=>{ if(!w.StartupOk()) throw new Stop("자동 시작 등록을 찾지 못했어요. 앱에서 \"Windows 시작 시 함께 실행\"을 켜 주세요."); r.facts["login.preparedUtc"]=DateTime.UtcNow.ToString("o"); r.facts["login.opened"]="yes"; },
            Asks=new[]{new Ask("tray_ok","창을 닫아도 트레이에 남고, 아이콘으로 다시 열렸나요?"),new Ask("login_ok","로그인한 뒤 앱을 열지 않았는데도 트레이에 부엉이가 나타났나요?")},
            Probe=(w,r)=>new List<Check>{ C("restarted","준비한 뒤 다시 로그인했어요",w.LogonUtc()>DateTime.Parse(r.F("login.preparedUtc"),null,System.Globalization.DateTimeStyles.RoundtripKind)), C("startup","자동 시작 등록이 그대로예요",w.StartupOk()), C("open","앱이 켜져 있어요",w.AppOpen()) }},
        new Step{Id="keep",Title="드라이버는 남기고 제거하기",Button="제거 프로그램 열기",Text="트레이의 부엉이 아이콘에서 앱을 완전히 종료하고 10초쯤 기다린 뒤, 제거 프로그램을 열어 주세요.\r\n\r\n\"PawnIO 드라이버도 같이 삭제할까요?\" 칸은 건드리지 말고 \"제거\"를 눌러요.",
            Act=(w,r)=>Remove(w,r,"keep"), Asks=new[]{new Ask("keep_box","드라이버 삭제 칸이 처음부터 꺼져 있었나요?")},
            Probe=(w,r)=>{ var l=RemoveChecks(w,r); l.Add(C("pawn","PawnIO 드라이버는 남아 있어요",w.Pawn()==0&&w.PackageAbsent()==false)); return l; }},
        new Step{Id="again",Title="다시 설치하기",Button="설치 프로그램 열기",Text="보고서와 드라이버가 남은 상태에서 다시 설치해요. 관리자 승인에는 \"예\"를 눌러 주세요.\r\n\r\n설치가 끝나면 시작 메뉴에서 앱을 열어 둔 채로 자동 확인을 눌러요.",
            Act=(w,r)=>Setup(w,r,"again"), Asks=new[]{new Ask("again_open","다시 설치한 앱도 오류 없이 열렸나요?")},
            Probe=(w,r)=>{ var l=InstallChecks(w,true); l.Add(C("open","앱이 켜져 있어요",w.AppOpen())); return l; }},
        new Step{Id="full",Title="드라이버까지 모두 제거하기",Button="제거 프로그램 열기",Text="앱을 트레이에서 완전히 종료하고 10초쯤 기다린 뒤, 제거 프로그램을 열어 주세요.\r\n\r\n이번에는 \"PawnIO 드라이버도 같이 삭제할까요?\" 칸을 켜고 \"제거\"를 눌러요. 다시 시작하라는 안내가 나오면 Windows를 다시 시작한 뒤, 다시 설치하지 말고 이 도구에서 자동 확인을 눌러 주세요.",
            Act=(w,r)=>Remove(w,r,"full"), Asks=new[]{new Ask("full_box","드라이버 삭제 칸을 직접 켜고 제거했나요?"),new Ask("reboot","\"설치하는 중\"에 다시 시작이 필요했을 때, 완료됐다고 하지 않고 다시 시작을 안내했나요? 그런 일이 없었다면 \"못 봤어요\"를 골라 주세요.")},
            Probe=(w,r)=>{ var l=RemoveChecks(w,r); int s=w.Pawn(); r.facts["full.service"]=s.ToString();
                l.Add(C("pawn","드라이버 서비스가 없어졌어요",s==1072?"드라이버 서비스가 다시 시작을 기다려요. Windows를 다시 시작한 뒤 한 번 더 확인해 주세요":null,s==1060)); l.Add(C("package","드라이버 파일과 패키지가 없어졌어요",w.PackageAbsent())); return l; }}
    };
    // After an installation the same steps run in another order: look at the app first, then remove everything and install again.
    static readonly Step[] AfterSteps=MakeAfter();
    static Step[] MakeAfter() {
        var l=new[]{"prep","app","login","keep","again","full","deny","undo","install"}.Select(id=>Steps.Single(s=>s.Id==id)).ToArray(); Step f=l[5],i=l[8]; var ask=f.Asks.Single(a=>a.Id=="reboot");
        l[5]=new Step{Id=f.Id,Title=f.Title,Button=f.Button,Text=f.Text,Act=f.Act,Probe=f.Probe,Asks=f.Asks.Where(a=>a!=ask).ToArray()};
        l[8]=new Step{Id=i.Id,Title="드라이버부터 다시 설치하기",Button=i.Button,Text="마지막 단계예요. "+i.Text,Act=i.Act,Probe=i.Probe,Asks=i.Asks.Concat(new[]{ask}).ToArray()};
        return l;
    }
    public static bool After(Rec r) { return r.F("mode")=="after"; }
    public static Step[] Plan(Rec r) { return After(r)?AfterSteps:Steps; }
    public static List<Check> Run(World w,Rec r,Step s) {
        if(s.Act!=null&&r.F(s.Id+".opened")==null) throw new Stop("먼저 \""+s.Button+"\"를 눌러 주세요.");
        var l=s.Probe(w,r); foreach(var c in l) r.auto[s.Id+"."+c.Id]=c.Ok==null?"unknown":c.Ok.Value?"yes":"no";
        return l;
    }
    // Labels are shown to the reviewer, keys are read by the release gate.
    public static readonly string[][] Keys={
        new[]{"cleanWindowsX64","설치한 적 없는 64비트 PC"},new[]{"standardUser","일반 권한으로 설치"},new[]{"noManualSetup","따로 할 일 없이 설치"},
        new[]{"webviewMissingAutoReady","WebView2가 없는 PC에서 자동 준비"},new[]{"officialDriverMissingAutoReady","드라이버가 없을 때 자동 준비"},new[]{"existingDriverSafelyRefreshed","드라이버가 있을 때 다시 준비"},
        new[]{"adminDeniedNoFalseSuccess","승인 거절을 바르게 안내"},new[]{"rebootRequiredNoFalseSuccess","다시 시작이 필요할 때 바르게 안내"},new[]{"freshCpuTempAndMHz","실제 온도와 클럭"},
        new[]{"autoClosesAfterInstall","설치 창 자동 닫힘"},new[]{"startMenuImmediatelyOpens","시작 메뉴에서 바로 열림"},new[]{"noConsoleOrSharingViolation","검은 창과 파일 오류 없음"},
        new[]{"trayLoginAndRemoval","트레이, 로그인 시작, 제거"},new[]{"reinstallAfterProfileOnly","설정만 남은 상태에서 재설치"},new[]{"pawnioUncheckedPreserved","선택하지 않으면 드라이버 보존"},
        new[]{"priorSettingsAndReportsPreserved","설정, 보고서, 바로가기 보존"},new[]{"noticesAudited","라이선스 고지"},new[]{"protectedComponentStageAbsentAfterInstall","설치 후 임시 폴더 없음"},new[]{"pawnioOptInRemoval","선택하면 드라이버 완전 제거"}
    };
    public static Dictionary<string,object> Evidence(Rec r) {
        int svc; if(!int.TryParse(r.F("full.service"),out svc)) svc=-1;
        bool stage=r.A("deny.stage")&&r.A("install.stage")&&r.A("again.stage");
        var e=new Dictionary<string,object>{
            {"setupSha256",r.setupSha256},{"testedUtc",DateTime.UtcNow.ToString("o")},{"startedUtc",r.startedUtc},{"reviewer",r.reviewer},{"device",r.device},{"tool","SwitchingBoxCheck 1.2"},
            {"cleanWindowsX64",r.A("prep.x64")&&r.A("prep.clean")&&r.A("prep.nopawn")},
            {"standardUser",r.A("prep.user")&&r.A("install.installed")},
            {"noManualSetup",r.H("inst_manual")&&r.A("install.installed")},
            {"webviewMissingAutoReady",r.F("webBefore")=="no"&&r.A("install.web")},
            {"officialDriverMissingAutoReady",r.F("install.pawnBefore")=="1060"&&r.A("install.pawn")},
            {"existingDriverSafelyRefreshed",r.F("again.pawnBefore")=="0"&&r.A("again.pawn")&&r.A("again.sensor")},
            {"adminDeniedNoFalseSuccess",r.H("deny_notice")&&r.A("deny.installed")&&r.A("deny.closed")&&r.A("deny.pawn")&&r.A("deny.sensor")},
            {"rebootRequiredNoFalseSuccess",r.H("reboot")},
            {"freshCpuTempAndMHz",r.H("app_temp")&&r.A("install.sensor")&&r.A("app.sensor")},
            {"autoClosesAfterInstall",r.H("inst_auto")&&r.A("install.closed")&&r.A("install.installed")&&r.A("again.closed")},
            {"startMenuImmediatelyOpens",r.H("app_open")&&r.A("app.open")},
            {"noConsoleOrSharingViolation",r.H("app_console")},
            {"trayLoginAndRemoval",r.H("tray_ok")&&r.H("login_ok")&&r.A("login.restarted")&&r.A("login.startup")&&r.A("login.open")&&new[]{"undo","keep","full"}.All(s=>r.A(s+".closed")&&r.A(s+".removed")&&r.A(s+".sensorGone"))},
            {"reinstallAfterProfileOnly",r.F("again.dataOnly")=="yes"&&r.A("again.installed")&&r.A("again.open")&&r.H("again_open")},
            {"pawnioUncheckedPreserved",r.H("keep_box")&&r.A("keep.pawn")},
            {"priorSettingsAndReportsPreserved",r.A("keep.data")&&r.A("full.data")&&r.A("undo.links")&&r.A("keep.links")&&r.A("full.links")},
            {"noticesAudited",r.H("app_notice")&&r.A("app.notices")},
            {"protectedComponentStageAbsentAfterInstall",stage},
            {"pawnioOptInRemoval",new Dictionary<string,object>{{"observedBeforeReinstall",r.H("full_box")&&r.A("full.removed")},{"serviceQueryWin32",svc},{"packageAbsent",r.A("full.package")},{"protectedComponentStageAbsent",r.A("undo.stage")&&r.A("keep.stage")&&r.A("full.stage")}}},
            {"observations",new Dictionary<string,object>{{"human",r.human},{"auto",r.auto},{"facts",r.facts.Where(f=>f.Key!="traces").ToDictionary(f=>f.Key,f=>f.Value)}}}
        };
        return e;
    }
    public static bool Pass(Dictionary<string,object> e,string key) {
        var d=e[key] as Dictionary<string,object>; if(d==null) return (bool)e[key];
        return (bool)d["observedBeforeReinstall"]&&(int)d["serviceQueryWin32"]==1060&&(bool)d["packageAbsent"]&&(bool)d["protectedComponentStageAbsent"];
    }
}

class Screen : Form {
    static readonly Color Bg=Color.FromArgb(18,14,22),Panel1=Color.FromArgb(29,23,35),Ink=Color.FromArgb(248,242,238),Soft=Color.FromArgb(205,193,204),Orange=Color.FromArgb(255,156,80),Teal=Color.FromArgb(86,226,234);
    readonly World w; readonly string dir; public Rec r;
    readonly Label title=new Label(),count=new Label(),say=new Label(); readonly FlowLayoutPanel body=new FlowLayoutPanel(); readonly Button next=new Button(),probe=new Button(),act=new Button();
    readonly Slit bar=new Slit(); FlowLayoutPanel results; TextBox name; List<Check> last; bool busy;
    sealed class Slit : Control {
        public float Value; public Slit() { DoubleBuffered=true; }
        protected override void OnPaint(PaintEventArgs e) {
            using(var b=new SolidBrush(Color.FromArgb(8,6,10))) e.Graphics.FillRectangle(b,ClientRectangle);
            using(var b=new SolidBrush(Orange)) e.Graphics.FillRectangle(b,0,Height/3,(int)(Width*Value),Math.Max(1,Height/3));
        }
    }
    static readonly double Scale1=ReadScale(); static double ReadScale() { using(var g=Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX/96.0; }
    static int S(int v) { return (int)Math.Round(v*Scale1); }
    int Wide { get { return body.ClientSize.Width-S(64)-SystemInformation.VerticalScrollBarWidth; } }
    public Screen(World world,string folder,Rec rec) {
        w=world; dir=folder; r=rec; AutoScaleMode=AutoScaleMode.None; Text="스위칭 박스 v24 새 PC 검수"; BackColor=Bg; ForeColor=Ink; Font=new Font("Malgun Gothic",10.5f);
        try { Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch(ArgumentException) {}
        var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea; ClientSize=new Size(Math.Min(S(820),area.Width-S(40)),Math.Min(S(760),area.Height-S(60)));
        StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        var top=new Panel{Dock=DockStyle.Top,Height=S(100)}; title.SetBounds(S(30),S(38),S(740),S(44)); title.Font=new Font("Malgun Gothic",18f,FontStyle.Bold); title.UseMnemonic=false;
        count.SetBounds(S(32),S(16),S(600),S(24)); count.ForeColor=Soft; bar.SetBounds(S(32),S(88),ClientSize.Width-S(64),S(6)); top.Controls.AddRange(new Control[]{count,title,bar});
        var foot=new Panel{Dock=DockStyle.Bottom,Height=S(76)}; say.SetBounds(S(32),S(14),ClientSize.Width-S(32+184+24),S(50)); say.ForeColor=Soft; say.TextAlign=ContentAlignment.MiddleLeft; say.UseMnemonic=false;
        Style(next,"다음",true); next.SetBounds(ClientSize.Width-S(184),S(16),S(152),S(44)); foot.Controls.AddRange(new Control[]{say,next});
        body.Dock=DockStyle.Fill; body.FlowDirection=FlowDirection.TopDown; body.WrapContents=false; body.AutoScroll=true; body.Padding=new Padding(S(30),S(8),S(10),S(8));
        Controls.Add(body); Controls.Add(top); Controls.Add(foot);
        next.Click+=(s,e)=>Next(); act.Click+=(s,e)=>Do(); probe.Click+=(s,e)=>Probe(); Draw();
    }
    void Style(Button b,string text,bool main) {
        b.Text=text; b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderColor=main?Orange:Color.FromArgb(92,78,100); b.BackColor=main?Orange:Color.FromArgb(44,36,52); b.ForeColor=main?Color.FromArgb(30,18,10):Ink; b.UseMnemonic=false;
    }
    Label Text1(string t,Color c,int gap) { return new Label{Text=t,ForeColor=c,AutoSize=true,MaximumSize=new Size(Wide,0),Margin=new Padding(0,0,0,S(gap)),UseMnemonic=false}; }
    void Save() { Directory.CreateDirectory(dir); var p=Path.Combine(dir,"진행 상황.json"); var t=p+".new"; File.WriteAllText(t,r.Json(),new UTF8Encoding(false)); if(File.Exists(p)) File.Replace(t,p,null); else File.Move(t,p); try { w.CopyLog(dir); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
    void Draw() {
        body.SuspendLayout(); foreach(var c in body.Controls.Cast<Control>().ToArray()) { body.Controls.Remove(c); if(c.Controls.Contains(act)) c.Controls.Remove(act); if(c.Controls.Contains(probe)) c.Controls.Remove(probe); c.Dispose(); }
        last=null; name=null; say.Text=""; bar.Value=(float)r.step/Rules.Plan(r).Length; bar.Invalidate();
        if(r.step>=Rules.Plan(r).Length) { DrawResult(); body.ResumeLayout(); return; }
        var s=Rules.Plan(r)[r.step]; title.Text=s.Title; count.Text=(r.step+1)+" / "+Rules.Plan(r).Length+" 단계"+(r.step>0&&Rules.After(r)?" · 설치 후 점검":""); Style(next,"다음",true);
        body.Controls.Add(Text1(s.Text,Ink,14));
        if(s.Id=="prep") {
            body.Controls.Add(Text1("검수하는 분의 이름 또는 별명",Soft,4));
            name=new TextBox{Width=S(280),BackColor=Panel1,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Text=r.reviewer??"",MaxLength=40,Margin=new Padding(0,0,0,S(14)),AccessibleName="검수하는 분의 이름 또는 별명"}; name.TextChanged+=(a,b)=>{r.reviewer=name.Text.Trim();Ready();}; body.Controls.Add(name);
        }
        var row=new FlowLayoutPanel{AutoSize=true,Margin=new Padding(0,0,0,S(12))};
        if(s.Act!=null) { Style(act,s.Button,false); act.Size=new Size(S(210),S(40)); act.Margin=new Padding(0,0,S(10),0); row.Controls.Add(act); }
        Style(probe,"자동 확인",false); probe.Size=new Size(S(130),S(40)); probe.Margin=new Padding(0); row.Controls.Add(probe); body.Controls.Add(row);
        results=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=new Padding(0,0,0,S(8))}; body.Controls.Add(results);
        if(s.Asks.Length>0) body.Controls.Add(Text1("직접 본 대로 골라 주세요",Soft,6));
        foreach(var q in s.Asks) {
            var id=q.Id; body.Controls.Add(Text1(q.Text,Ink,2)); var line=new FlowLayoutPanel{AutoSize=true,Margin=new Padding(0,0,0,S(10))};
            foreach(var o in new[]{new[]{"yes","예"},new[]{"no","아니요"},new[]{"unseen","못 봤어요"}}) {
                var v=o[0]; string had; r.human.TryGetValue(id,out had);
                var b=new RadioButton{Text=o[1],AutoSize=true,ForeColor=Ink,Checked=had==v,Margin=new Padding(0,0,S(22),0),AccessibleName=q.Text+" "+o[1]}; b.CheckedChanged+=(a,e)=>{ if(b.Checked) { r.human[id]=v; Ready(); } }; line.Controls.Add(b);
            }
            body.Controls.Add(line);
        }
        body.ResumeLayout(); Ready();
    }
    void Ready() {
        if(r.step>=Rules.Plan(r).Length) return; var s=Rules.Plan(r)[r.step]; bool answered=s.Asks.All(q=>r.human.ContainsKey(q.Id));
        bool ok=!busy&&last!=null&&answered; if(s.Id=="prep") ok=ok&&!String.IsNullOrEmpty(r.reviewer)&&last.All(c=>c.Info||c.Ok==true);
        next.Enabled=ok; next.BackColor=ok?Orange:Color.FromArgb(70,54,48); act.Enabled=probe.Enabled=!busy;
    }
    void Show(List<Check> l) {
        last=l; results.SuspendLayout(); foreach(var c in results.Controls.Cast<Control>().ToArray()) c.Dispose();
        foreach(var c in l) results.Controls.Add(Text1((c.Info?"· "+c.Label:c.Ok==true?"✓ "+c.Label:c.Ok==null?"? 읽지 못함: "+c.Label:c.Bad!=null?"✕ "+c.Bad:"✕ 아직 이 상태가 아니에요: \""+c.Label+"\""),c.Info?Soft:c.Ok==true?Teal:Orange,4));
        results.ResumeLayout(); bool bad=l.Any(c=>!c.Info&&c.Ok!=true); say.Text=bad?"확인되지 않은 항목이 있어요. 안내대로 한 뒤 자동 확인을 다시 눌러 주세요.":"자동 확인을 마쳤어요.";
        if(Rules.Plan(r)[r.step].Id=="prep"&&bad&&Rules.After(r)) say.Text="✕ 표시를 해결한 뒤 자동 확인을 다시 눌러 주세요."; else if(Rules.Plan(r)[r.step].Id=="prep"&&bad) {
            var t=r.F("traces"); string m="이대로는 시작할 수 없어요. 아무것도 바꾸지 않았어요. 설치한 적 없는 PC에서 하거나, 이 폴더의 SwitchingBoxSetup.exe로 v24를 설치한 뒤 다시 열어 \"설치 후 점검\"을 해 주세요.";
            if(!String.IsNullOrEmpty(t)) m+="\r\n찾은 흔적:\r\n"+String.Join("\r\n",t.Split('\n').Take(6))+(t.Split('\n').Length>6?"\r\n외 "+(t.Split('\n').Length-6)+"개":"");
            results.Controls.Add(Text1(m,Soft,6)); say.Text="위 안내를 확인해 주세요.";
        }
    }
    void Do() {
        try { Rules.Plan(r)[r.step].Act(w,r); Save(); last=null; say.Text=Rules.Plan(r)[r.step].Id=="login"?"준비됐어요. 이제 Windows를 다시 시작하고, 이 도구를 다시 열어 주세요.":"안내대로 끝낸 뒤 자동 확인을 눌러 주세요."; Ready(); }
        catch(Stop e) { say.Text=e.Message; } catch(System.ComponentModel.Win32Exception e) { say.Text="열지 못했어요: "+e.Message; } catch(IOException e) { say.Text=e.Message; } catch(UnauthorizedAccessException e) { say.Text=e.Message; }
    }
    void Probe() {
        var s=Rules.Plan(r)[r.step]; if(s.Act!=null&&r.F(s.Id+".opened")==null) { say.Text="먼저 \""+s.Button+"\"를 눌러 주세요."; return; }
        busy=true; Ready(); say.Text="확인하고 있어요. 15초쯤 걸릴 수 있어요…";
        var t=new Thread(()=>{ List<Check> l=null; string err=null; try { l=Rules.Run(w,r,s); } catch(Exception e) { err=e.Message; }
            try { BeginInvoke(new Action(()=>{ busy=false; if(l!=null) { Show(l); try { Save(); } catch(Exception e) { say.Text="기록을 저장하지 못했어요. ZIP을 바탕화면 같은 곳에 풀어 주세요. "+e.Message; last=null; } } else say.Text="확인하지 못했어요: "+err; Ready(); })); } catch(InvalidOperationException) {} });
        t.IsBackground=true; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Next() {
        if(r.step>=Rules.Plan(r).Length) { using(Process.Start("explorer.exe","\""+dir+"\"")) {} return; }
        var s=Rules.Plan(r)[r.step];
        if((last.Any(c=>!c.Info&&c.Ok!=true)||s.Asks.Any(q=>r.human[q.Id]=="no"))&&MessageBox.Show(this,"통과하지 못한 항목이 있어요. 그대로 기록하고 다음으로 갈까요?\r\n다음으로 가면 이 단계로 돌아올 수 없어요.",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        r.step++; try { Save(); } catch(Exception e) { r.step--; say.Text="기록을 저장하지 못했어요. "+e.Message; return; }
        Draw();
    }
    void DrawResult() {
        var e=Rules.Evidence(r); int n=Rules.Keys.Count(k=>Rules.Pass(e,k[0])); title.Text="검수를 마쳤어요"; count.Text="결과";
        body.Controls.Add(Text1(n==Rules.Keys.Length?"모든 항목을 확인했어요.":Rules.Keys.Length+"개 중 "+n+"개를 확인했어요. 나머지는 통과로 기록하지 않았어요.",Ink,10));
        if(Rules.After(r)) body.Controls.Add(Text1("설치 후 점검이라 \"설치한 적 없는 PC\"와 \"WebView2 자동 준비\"는 확인할 수 없어요. 공개 전에는 설치한 적 없는 PC의 검수가 한 번 더 필요해요.",Soft,10));
        var t=new StringBuilder("스위칭 박스 v24 새 PC 검수 결과"+(Rules.After(r)?" (설치 후 점검)":"")+"\r\n검수: "+r.reviewer+"\r\nPC: "+r.device+"\r\n설치 파일 SHA-256: "+r.setupSha256+"\r\n\r\n");
        foreach(var k in Rules.Keys) { bool ok=Rules.Pass(e,k[0]); string line=(ok?"✓ ":"✕ 확인 안 됨: ")+k[1]; body.Controls.Add(Text1(line,ok?Teal:Orange,2)); t.AppendLine(line); }
        body.Controls.Add(Text1("\"검수 기록\" 폴더를 통째로 보내 주세요. 폴더에는 적어 주신 이름, PC 모델, 검수 결과, 바탕화면 바로가기 이름과 설치 프로그램 기록(Windows 사용자 이름이 보일 수 있어요)이 들어 있어요.",Soft,4));
        try { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir,"새 PC 검수 기록.json"),new JavaScriptSerializer().Serialize(e),new UTF8Encoding(false)); File.WriteAllText(Path.Combine(dir,"검수 결과.txt"),t.ToString(),new UTF8Encoding(true)); say.Text="결과를 저장했어요."; }
        catch(Exception x) { say.Text="결과를 저장하지 못했어요. "+x.Message; }
        Style(next,"기록 폴더 열기",true); next.Enabled=true;
    }
}

static class Program {
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
#if QA
        return Qa.Run(args);
#else
        bool first; using(var one=new Mutex(true,@"Local\SwitchingBox.NewPcCheck",out first)) {
            if(!first) { MessageBox.Show("검수 도구가 이미 열려 있어요.","스위칭 박스 v24 새 PC 검수"); return 1; }
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"검수 기록"),p=Path.Combine(dir,"진행 상황.json"); var r=new Rec();
            if(File.Exists(p)) try { r=Rec.Load(File.ReadAllText(p)); } catch(Exception) { MessageBox.Show("이전 기록을 읽지 못했어요. 기록을 지우지 않고 멈출게요.\r\n"+p,"스위칭 박스 v24 새 PC 검수"); return 1; }
            if(!File.Exists(World.SetupPath)) { MessageBox.Show("같은 폴더에 SwitchingBoxSetup.exe가 없어요. ZIP을 모두 푼 뒤 다시 열어 주세요.","스위칭 박스 v24 새 PC 검수"); return 1; }
            Application.Run(new Screen(new World(),dir,r)); return 0;
        }
#endif
    }
}
