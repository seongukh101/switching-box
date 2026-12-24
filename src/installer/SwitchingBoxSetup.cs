using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

internal static class Setup {
    static bool? languageOverride; static bool isolatedQa;
    static bool English {
        get {
            if(languageOverride.HasValue) return languageOverride.Value;
            try {
                string f=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SwitchingBox.NightOptimization.v25","Language.txt");
                if(File.Exists(f)) { string v=File.ReadAllText(f).Trim(); if(v=="en")return true; if(v=="ko")return false; }
            } catch {}
            return !System.Globalization.CultureInfo.CurrentUICulture.Name.StartsWith("ko",StringComparison.OrdinalIgnoreCase);
        }
    }
    static string Ui(string ko,string en){return English?en:ko;}
    const string App = "Switching Box v25";
    const string Marker = "SwitchingBox.NightOptimization.Installer.v25";
    const string Launcher = "OwlDashboard.Launcher.exe";
    const string Maint = "SwitchingBoxMaintenance.exe";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SwitchingBox.NightOptimization.Installer.v25";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SwitchingBox.NightOptimization.Installer.v25");
    static readonly string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static readonly string Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static readonly string Startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    static readonly string Self = Assembly.GetExecutingAssembly().Location;

    [STAThread] static int Main(string[] args) {
        try {
            if(args.Length==4 && args[0]=="--component-worker") return ComponentWorker(args[1],args[2],args[3]);
            if (args.Length == 2 && args[0] == "--verify") { languageOverride=false; isolatedQa=true; try { Verify(args[1]); return 0; } catch(Exception e) { File.WriteAllText(args[1], "FAIL: "+e.ToString()); return 1; } }
            if (args.Length == 1 && (args[0] == "--preview" || args[0] == "--preview-remove" || args[0] == "--preview-en" || args[0] == "--preview-remove-en")) { if(args[0].EndsWith("-en"))languageOverride=true;
                Application.EnableVisualStyles();
                using (var ui = new Screen(args[0].StartsWith("--preview-remove"), true)) Application.Run(ui);
                return 0;
            }
            // Release candidate supports installation and removal.
            if (args.Length == 3 && args[0] == "--remove-worker") {
                Environment.CurrentDirectory=Environment.SystemDirectory;
                int id; long started;
                if (!int.TryParse(args[1], out id) || !long.TryParse(args[2], out started)) return 2;
                try { using (var p = Process.GetProcessById(id)) {
                    if (p.StartTime.ToUniversalTime().Ticks == started && !p.WaitForExit(12000)) throw new IOException(Ui("제거 프로그램을 다시 실행해 주세요.", "Please run the uninstaller again."));
                }} catch (ArgumentException) {}
                Application.EnableVisualStyles();
                using (var ui = new Screen(true, false)) Application.Run(ui);
                // The temporary executable is placed in a uniquely named temp folder; Windows may clean it later.
                return 0;
            }
            if (args.Length == 1 && args[0] == "--remove") {
                // The Start menu link starts here with the app folder as working folder. Never hold the folder we are about to delete.
                Environment.CurrentDirectory=Environment.SystemDirectory;
                if (!Same(Self, Path.Combine(Root, Maint))) throw new IOException(Ui("시작 메뉴에서 Switching Box v25 Uninstall을 열어 주세요.","Open Switching Box v25 Uninstall from Start."));
                string tmp = Path.Combine(Path.GetTempPath(),"SwitchingBoxMaintenance-" + Guid.NewGuid());
                Directory.CreateDirectory(tmp);
                string copy = Path.Combine(tmp, Maint);
                File.Copy(Self, copy, false);
                using (var current = Process.GetCurrentProcess())
                using (var child = Process.Start(new ProcessStartInfo(copy,"--remove-worker "+current.Id+" "+current.StartTime.ToUniversalTime().Ticks) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })) {}
                return 0;
            }
            if (args.Length != 0) return 2;
            Application.EnableVisualStyles();
            using (var ui = new Screen(HasRegistration(Root) || Owned(Root), false)) Application.Run(ui);
            return 0;
        } catch(Exception e) {
            MessageBox.Show(e.Message, Ui(App,"Switching Box"), MessageBoxButtons.OK, MessageBoxIcon.Error); return 1;
        }
    }
    sealed class Screen : Form {
        readonly bool removing, preview;
        readonly Button action, cancel;
        readonly Label status; readonly ProgressBar removalBar;
        readonly CheckBox removePawn;
        public Screen(bool remove, bool safePreview) {
            removing=remove; preview=safePreview;
            Text=Ui("스위칭 박스 v25","Switching Box v25") + (remove ? Ui(" 제거", " Uninstall") : Ui(" 설치", " Setup"));
            BackColor=Color.FromArgb(24,25,30); ForeColor=Color.WhiteSmoke;
            Font=new Font(English?"Segoe UI":"Malgun Gothic",10f); ClientSize=new Size(535,remove?332:260);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
            Icon=Icon.ExtractAssociatedIcon(Self); AutoScaleMode=AutoScaleMode.Dpi;
            var title=new Label { Left=25,Top=22,Width=480,Height=40,Font=new Font(Font.FontFamily,19f,FontStyle.Bold),Text=Text,ForeColor=Color.FromArgb(255,169,100) };
            var note=new Label {Left=27,Top=77,Width=484,Height=72,Text=remove ?
                Ui("이 버전의 앱과 자동 시작만 제거해요.\r\n다른 버전과 보고서, 개인 설정은 그대로 남겨요.", "Removes only this version and its startup registration.\r\nOther versions, reports and personal settings are kept.") :
                Ui("앱과 필요한 구성 요소를 이 설치에서 연결해요.\r\n기존 PawnIO는 유지해요. 없으면 공식 드라이버를 설치하며 관리자 승인이 필요할 수 있어요.", "Installs the app and required components.\r\nExisting PawnIO is kept. If missing, the official driver can be installed with administrator approval.")};
            status=new Label {Left=27,Top=remove?207:157,Width=480,Height=32,ForeColor=Color.Silver,Text=preview?Ui("화면 검수 모드 · 변경 없음", "Preview mode · No changes"):""};
            action=new Button {Left=270,Top=remove?273:201,Width=113,Height=38,Text=remove?Ui("제거", "Uninstall"):Ui("설치", "Install"),Enabled=!preview,BackColor=Color.FromArgb(245,153,82),ForeColor=Color.FromArgb(25,20,17),FlatStyle=FlatStyle.Flat};
            cancel=new Button {Left=395,Top=remove?273:201,Width=113,Height=38,Text=preview?Ui("닫기", "Close"):Ui("취소", "Cancel"),BackColor=Color.FromArgb(51,54,64),ForeColor=Color.WhiteSmoke,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            Controls.AddRange(new Control[]{title,note,status,action,cancel}); AcceptButton=action; CancelButton=cancel;
            if(remove) {
                removalBar=new ProgressBar { Left=27,Top=245,Width=480,Height=8,Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=28,Visible=false };
                Controls.Add(removalBar);
                removePawn=new CheckBox { Left=27,Top=142,Width=484,Height=26,
                    Text=Ui("PawnIO 드라이버도 같이 삭제할까요?", "Also remove the PawnIO driver?"),Checked=false,Enabled=safePreview||(PawnPresent()&&!LegacySensorPresent()&&!LegacyAppPresent()),
                    ForeColor=Color.WhiteSmoke };
                var shared=new Label {Left=47,Top=172,Width=460,Height=27,ForeColor=Color.Silver,
                    Text=Ui("이전 센서가 있으면 선택할 수 없어요. 다른 앱도 영향을 받을 수 있어요.", "Unavailable with older sensor helpers. Other apps may be affected.")};
                Controls.AddRange(new Control[]{removePawn,shared});
            }
            action.Click+=(s,e)=>Apply();
        }
        void Apply() {
            try {
                if (removing) {
                    action.Enabled=false; cancel.Enabled=false; removePawn.Enabled=false; ControlBox=false; removalBar.Visible=true;
                    Remove(Root,Setup.Menu,Startup,true,Desktop,removePawn.Checked,null,m=>{status.Text=m; Refresh();});
                    Close(); return; }
                else { action.Enabled=false; cancel.Enabled=false; status.Text=Ui("필요한 구성 요소를 확인하는 중이에요…", "Checking required components…"); Refresh(); string warning=null; Install(Root,Setup.Menu,true,m=>{status.Text=m; Refresh();},Desktop,m=>warning=m); if(warning!=null) MessageBox.Show(this,Ui("스위칭 박스는 설치했어요. 온도·클럭 연결은 보류됐어요.\r\n\r\n", "Switching Box was installed. Temperature and clock sensors are not connected.\r\n\r\n")+warning,Ui(App,"Switching Box"),MessageBoxButtons.OK,MessageBoxIcon.Information); Close(); return; }

            } catch(Exception e) { action.Enabled=true; cancel.Enabled=true; status.Text=removing?Ui("제거 작업을 끝내지 못했어요.", "Uninstall could not be completed."):Ui("설치하지 않았어요.", "Installation did not complete."); if(removing){ControlBox=true;removalBar.Visible=false;} MessageBox.Show(this, e.Message, Ui(App,"Switching Box"), MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
    }

    static bool Same(string a,string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
    static void Check(string p) {
        for (string q=Path.GetFullPath(p); q!=null; q=Path.GetDirectoryName(q)) {
            try { if ((File.GetAttributes(q)&FileAttributes.ReparsePoint)!=0) throw new IOException(Ui("연결 경로는 변경하지 않아요.", "Linked paths are not modified.")); }
            catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
        }
    }
    static bool Owned(string root) {
        Check(root); string p=Path.Combine(root, Marker); Check(p);
        return File.Exists(p) && File.ReadAllText(p) == Marker;
    }
    static bool HasRegistration(string root) {
        using(var k=Registry.CurrentUser.OpenSubKey(UninstallKey)) {
            string maintained="\""+Path.Combine(root,Maint)+"\" --remove";
            return k!=null && Same(k.GetValue("InstallLocation") as string,root) &&
                Same(k.GetValue("UninstallString") as string,maintained);
        }
    }
    static bool PayloadMatch(string file,ZipArchiveEntry entry) {
        if(!File.Exists(file))return false;
        using(var sha=System.Security.Cryptography.SHA256.Create())
        using(var disk=File.OpenRead(file))
        using(var known=entry.Open())
            return sha.ComputeHash(disk).SequenceEqual(sha.ComputeHash(known));
    }
    static string Link(string dir,bool removal) { return Path.Combine(dir, App+(removal?" Uninstall":"")+".lnk"); }
    static void WithLink(string path, Action<dynamic> fn) {
        Check(path); object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); object lnk=null;
        try { lnk=((dynamic)shell).CreateShortcut(path); fn(lnk); }
        finally { if(lnk!=null) Marshal.FinalReleaseComObject(lnk); Marshal.FinalReleaseComObject(shell); }
    }
    static void MakeLink(string path,string target,string args,string icon) {
        if(File.Exists(path)) throw new IOException(Ui("같은 이름의 시작 메뉴 항목이 이미 있어요.", "A Start menu entry with this name already exists."));
        WithLink(path,l=> {
            l.TargetPath=target; l.Arguments=args; l.WorkingDirectory=Path.GetDirectoryName(target); l.IconLocation=icon+",0"; l.Save();
        });
        if(!MatchesLink(path,target,args)) throw new IOException(Ui("시작 메뉴 등록을 확인하지 못했어요.", "Could not verify the Start menu registration."));
    }
    static bool MatchesLink(string p,string target,string args) {
        Check(p); if(!File.Exists(p))return false;
        bool same=false;
        WithLink(p,l=>same=Same((string)l.TargetPath,target) && (string)l.Arguments==args);
        return same;
    }
    static void DropLink(string p,string target,string args) { if(MatchesLink(p,target,args)) File.Delete(p); }

    static ZipArchive Payload() {
        var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("SwitchingBox.App.zip");
        if(s==null) throw new IOException(Ui("설치 파일 안에서 앱을 찾을 수 없어요.", "App files are missing from the installer."));
        return new ZipArchive(s,ZipArchiveMode.Read,false);
    }
    static string ResolveEntry(string parent,string entry) {
        if(String.IsNullOrWhiteSpace(entry)||entry.IndexOf(':')>=0||Path.IsPathRooted(entry)) throw new InvalidDataException(Ui("잘못된 설치 파일 이름이에요.", "Invalid installer file name."));
        string prefix=Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        string p=Path.GetFullPath(Path.Combine(parent,entry));
        if(!p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Ui("설치 폴더 밖에는 파일을 쓸 수 없어요.","Files cannot be written outside the installation folder."));
        return p;
    }
    [DllImport("kernel32.dll")] static extern void GetNativeSystemInfo(IntPtr info);
    static bool IsX64() {
        var p=Marshal.AllocHGlobal(64);
        try { GetNativeSystemInfo(p); return Marshal.ReadInt16(p)==9; } finally { Marshal.FreeHGlobal(p); }
    }
    static bool LegacyAppPresent() { try { string p=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SwitchingBox.NightOptimization.Installer.v24",Launcher); return File.Exists(p); } catch { return true; } }
    static bool LegacySensorPresent() {
        try { string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return Directory.GetDirectories(pf,"SwitchingBox.FullPilotSensor.v*-*").Any(p=>!Path.GetFileName(p).StartsWith("SwitchingBox.FullPilotSensor.v25-",StringComparison.OrdinalIgnoreCase)) ||
                Directory.GetDirectories(pf,"SwitchingBox.GuiPilotSensor.*").Length>0 ||
                Directory.GetDirectories(pf,"SwitchingBox.PilotSensor.*").Length>0 ||
                Directory.GetDirectories(pf,"SwitchingBox.SensorStartup.*").Length>0;
        } catch { return true; }
    }
    static bool PawnPresent() {
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) return k!=null;
    }
    // Registration can outlive a removed driver. Don't infer readiness from the key alone.
    static bool RegisteredPawnFile(string raw,string windows,Func<string,bool> exists) {
        if(String.IsNullOrWhiteSpace(raw)) return false;
        string file=Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
        if(file.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))
            file=Path.Combine(windows,file.Substring(12));
        else if(file.StartsWith(@"System32\",StringComparison.OrdinalIgnoreCase))
            file=Path.Combine(windows,file);
        else if(file.StartsWith(@"\??\",StringComparison.OrdinalIgnoreCase)) file=file.Substring(4);
        try {
            if(!Path.IsPathRooted(file)||!Same(Path.GetFileName(file),"PawnIO.sys"))return false;
            string target=Path.GetFullPath(file);
            string prefix=Path.Combine(windows,"System32")+Path.DirectorySeparatorChar;
            return target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&exists(target);
        } catch(ArgumentException) {return false;} catch(NotSupportedException){return false;}
    }
    static bool PawnFileReady() {
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")){
            if(k==null || Convert.ToInt32(k.GetValue("DeleteFlag",0))!=0) return false;
            return RegisteredPawnFile(k.GetValue("ImagePath") as string,Environment.GetFolderPath(Environment.SpecialFolder.Windows),File.Exists);
        }
    }
    static void LogSetup(string message) { if(isolatedQa)return;
        try { File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SwitchingBox-Setup-v25.log"),DateTimeOffset.Now.ToString("o")+" "+message+Environment.NewLine); }
        catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    static bool WebViewPresent() {
        foreach(var h in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var v in new[]{RegistryView.Registry64,RegistryView.Registry32})
        using(var baseKey=RegistryKey.OpenBaseKey(h,v))
        using(var clients=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\Clients")) {
            if(clients==null) continue;
            using(var entry=clients.OpenSubKey("{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}")) {
                Version ver;
                if(entry!=null && Version.TryParse(entry.GetValue("pv") as string,out ver) && ver.Major>0) return true;
            }
        }
        return false;
    }
    static string Sha(string path) {
        using(var f=File.OpenRead(path)) using(var h=System.Security.Cryptography.SHA256.Create())
          return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    static bool TrustedPublisher(string exe,string expected) {
        var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var quote=exe.Replace("'","''");
        string command="$s=Get-AuthenticodeSignature -LiteralPath '"+quote+"'; if($s.Status -eq 'Valid' -and $s.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -ceq '"+expected+"'){exit 0};exit 1";
        string encoded=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));
        return Run(ps,"-NoProfile -NonInteractive -EncodedCommand "+encoded,false,true)==0;
    }
    static int Run(string file,string args,bool shell,bool hidden) {
        var pi=new ProcessStartInfo(file,args) {UseShellExecute=shell,CreateNoWindow=hidden,WindowStyle=hidden?ProcessWindowStyle.Hidden:ProcessWindowStyle.Normal};
        using(var p=Process.Start(pi)) { if(p==null) throw new IOException(Ui("구성 요소 설치를 시작하지 못했어요.", "Could not start component installation.")); p.WaitForExit(); return p.ExitCode; }
    }
    static void EnsureWebView(string stage,Action<string> progress) {
        if(!WebViewPresent()) {
            var web=Path.Combine(stage,"MicrosoftEdgeWebview2Setup.exe");
            progress(Ui("Microsoft WebView2를 준비하는 중이에요…", "Preparing Microsoft WebView2…"));
            try {
                using(var client=new System.Net.WebClient()) client.DownloadFile("https://go.microsoft.com/fwlink/p/?LinkId=2124703",web);
                using(var locked=new FileStream(web,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(!TrustedPublisher(web,"Microsoft Corporation")) throw new IOException(Ui("Microsoft WebView2 설치 파일의 서명을 확인하지 못했어요.", "Could not verify the Microsoft WebView2 installer signature."));
                    var code=Run(web,"/silent /install",false,true);
                    if(code!=0||!WebViewPresent()) throw new IOException(Ui("WebView2 설치를 확인하지 못했어요. 회사 PC라면 IT 담당자에게 문의해 주세요.", "Could not verify WebView2 installation. On a managed PC, contact IT."));
                }
            } finally { if(File.Exists(web)) File.Delete(web); }
        }
    }
    static void InstallPawn(string stage,Action<string> progress) {
        string pawn=Path.Combine(stage,@"SensorSetup\PawnIO_setup.exe");
        using(var locked=new FileStream(pawn,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            if(Sha(pawn)!="1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032" || !TrustedPublisher(pawn,"namazso.eu"))
                throw new IOException(Ui("공식 PawnIO 설치 파일을 확인하지 못했어요.", "Could not verify the official PawnIO installer."));
            EnsurePawn(PawnPresent,PawnFileReady,(mode)=>RunPawn(pawn,mode),progress);
        }
    }
    static int RunPawn(string pawn,string mode) {
        using(var p=Process.Start(new ProcessStartInfo(pawn,mode+" -silent") {
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
        })){
            if(p==null)throw new IOException(Ui("공식 PawnIO 설치 도구를 시작하지 못했어요.", "Could not start the official PawnIO installer."));
            p.WaitForExit();
            LogSetup("PawnIO "+mode+" exit="+p.ExitCode);
            return p.ExitCode;
        }
    }
    static bool PawnInfIdentity(string text) {
        return System.Text.RegularExpressions.Regex.IsMatch(text,@"(?im)^[ \t]*Provider[ \t]*=[ \t]*""namazso""[ \t]*(?:;[^\r\n]*)?\r?$") &&
               System.Text.RegularExpressions.Regex.IsMatch(text,@"(?im)^[ \t]*CatalogFile[ \t]*=[ \t]*PawnIO\.cat[ \t]*(?:;[^\r\n]*)?\r?$") &&
               text.IndexOf(@"Root\PawnIO",StringComparison.OrdinalIgnoreCase)>=0;
    }
    static int RemoveIdentifiedPawnPackage(Action<string> progress) {
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows), raw;
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) {
            raw=k==null?null:k.GetValue("ImagePath") as string;
        }
        if(!RegisteredPawnFile(raw,win,File.Exists)) return 1168;
        string driver=Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
        if(driver.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))driver=Path.Combine(win,driver.Substring(12));
        else if(driver.StartsWith(@"System32\",StringComparison.OrdinalIgnoreCase))driver=Path.Combine(win,driver);
        else if(driver.StartsWith(@"\??\",StringComparison.OrdinalIgnoreCase))driver=driver.Substring(4);
        string folder=Path.GetDirectoryName(Path.GetFullPath(driver));
        string store=Path.Combine(win,@"System32\DriverStore\FileRepository")+Path.DirectorySeparatorChar;
        if(!folder.StartsWith(store,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(folder).StartsWith("pawnio.inf_",StringComparison.OrdinalIgnoreCase))return 1168;
        string inf=Path.Combine(folder,"pawnio.inf"), cat=Path.Combine(folder,"PawnIO.cat");
        Check(inf); Check(cat);
        if(!File.Exists(inf)||!File.Exists(cat)||!PawnInfIdentity(File.ReadAllText(inf)))return 1168;
        string hash=Sha(inf);
        string matches=Directory.EnumerateFiles(Path.Combine(win,"INF"),"oem*.inf")
            .Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"\Aoem[0-9]+\.inf\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .Where(p=>Same(Sha(p),hash)).Take(2).Aggregate("",(a,p)=>a==""?p:a+"|"+p);
        if(matches==""||matches.Contains("|"))return 1168;
        Check(matches);
        if(!PawnInfIdentity(File.ReadAllText(matches))||!Same(Sha(matches),hash))return 1168;
        string pkg=Path.GetFileName(matches);
        progress(Ui("Windows에서 확인된 PawnIO 패키지만 정리하는 중이에요…", "Cleaning only PawnIO packages identified by Windows…"));
        using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"pnputil.exe"),"/delete-driver "+pkg+" /uninstall"){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
        })){
            if(p==null)return 31;
            p.WaitForExit();
            LogSetup("PawnIO residual package "+pkg+" Windows removal exit="+p.ExitCode);
            return p.ExitCode;
        }
    }
    static void EnsurePawn(Func<bool> registered,Func<bool> ready,Func<string,int> official,Action<string> progress) {
        if(registered()) {
            if(!ready()) throw new IOException(Ui("기존 PawnIO 상태를 확인할 수 없어 변경하지 않았어요.","Existing PawnIO could not be verified; it was left unchanged."));
            progress(Ui("기존 PawnIO를 그대로 사용해요.","Reusing existing PawnIO.")); return;
        }
        int installed=official("-install");
        if(installed!=0||!registered()||!ready())throw new IOException(Ui("PawnIO 설치를 확인하지 못했어요.","Could not verify PawnIO installation.")+" "+installed);
    }
    static void RefreshPawn(Func<bool> registered,Func<bool> validFile,Func<string,int> official,Action<string> progress,Func<int> repair=null) {
        if(registered()) {
            progress(Ui("공식 도구로 기존 PawnIO를 제거하는 중이에요…", "Removing existing PawnIO using the official tool…"));
            int removed=official("-uninstall");
            if(removed==3010||removed==1641)
                throw new IOException(Ui("기존 PawnIO 제거를 마치려면 Windows를 재시작하고 스위칭 박스 설치를 다시 열어 주세요.", "Restart Windows to complete PawnIO removal, then reopen Switching Box Setup."));
            if(removed!=0 && removed!=1060)
                throw new IOException(Ui("공식 PawnIO 제거가 완료되지 않았어요. 오류 코드: ", "Official PawnIO removal did not complete. Error code: ")+removed+".");
            if(registered() && validFile()){
                int result=repair==null?1168:repair();
                if(result==3010||result==1641)
                    throw new IOException(Ui("Windows 드라이버 정리를 완료하려면 재시작이 필요해요.", "Restart Windows to complete driver cleanup."));
                if(result!=0||validFile())
                    throw new IOException(Ui("공식 제거기는 성공을 보고했지만 PawnIO 패키지가 남았어요. Windows 정리 상태: ", "The official uninstaller reported success, but a PawnIO package remains. Windows cleanup status: ")+result+Ui(". 파일은 직접 지우지 마세요.", ". Do not delete driver files manually."));
            }
        }
        progress(Ui("공식 PawnIO를 다시 설치하는 중이에요…", "Reinstalling official PawnIO…"));
        int installed=official("-install");
        if(installed==3010||installed==1641)
            throw new IOException(Ui("PawnIO 설치에 Windows 재시작이 필요해요. 작업을 저장하고 다시 시작해 주세요.", "PawnIO requires a Windows restart. Save your work and restart."));
        if(installed!=0 || !registered() || !validFile())
            throw new IOException(Ui("PawnIO 설치를 확인하지 못했어요. 오류 코드: ", "Could not verify PawnIO installation. Error code: ")+installed+".");
    }
    static bool FreshSensors(string dir,bool current=false) {
        if(!File.Exists(Path.Combine(dir,"TaskAcl-v2.ok"))) return false;
        var snapshot=new FileInfo(Path.Combine(dir,"Sensor.json"));
        if(!snapshot.Exists || snapshot.Length==0 || snapshot.Length>4096 ||
           (DateTime.UtcNow-snapshot.LastWriteTimeUtc).TotalSeconds>5) return false;
        try {
            string text=File.ReadAllText(snapshot.FullName);
            return (!current || System.Text.RegularExpressions.Regex.IsMatch(text,"\"sensorSchema\"\\s*:\\s*3(?:[,}])")) && (System.Text.RegularExpressions.Regex.IsMatch(text,"\"temp\"\\s*:\\s*[0-9]") ||
                   System.Text.RegularExpressions.Regex.IsMatch(text,"\"clockMHz\"\\s*:\\s*[0-9]"));
        } catch(IOException) { return false; }
    }
    static void ConnectSensors(string stage,Action<string> progress) {
        string sid=WindowsIdentity.GetCurrent().User.Value;
        var programFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var sensor=Path.Combine(programFiles,"SwitchingBox.FullPilotSensor.v25-"+sid);
        var legacy=Path.Combine(programFiles,"SwitchingBox.FullPilotSensor.v18-"+sid);
        if(FreshSensors(legacy,true)) return;
        if(LegacySensorPresent()) throw new IOException(Ui("이전 센서 구성은 유지했어요. 기존 앱의 센서 상태를 확인해 주세요.","A previous sensor helper was left unchanged. Check sensor status in the earlier app."));
        if(FreshSensors(sensor,true)) return;
        progress(Ui("CPU 온도와 클럭 센서를 연결하는 중이에요…", "Connecting CPU temperature and clock sensors…"));
        string folder=Path.Combine(stage,"SensorSetup");
        string script=Path.Combine(folder,"Set-SensorStartup.ps1");
        var locks=new System.Collections.Generic.List<FileStream>();
        try {
            foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories)) locks.Add(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read));
            var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            using(var p=Process.Start(new ProcessStartInfo(ps,"-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File \""+script+"\" -Mode Enable -ExpectedSid "+sid) {
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
            })) {
                if(p==null) throw new IOException(Ui("센서 연결을 시작하지 못했어요.", "Could not start sensor connection."));
                p.WaitForExit();
                LogSetup("Sensor helper exit="+p.ExitCode);
                if(p.ExitCode!=0 || !File.Exists(Path.Combine(sensor,"TaskAcl-v2.ok")))
                    throw new IOException(Ui("센서 연결에 실패했어요. 연결 코드: ", "Sensor connection failed. Code: ")+p.ExitCode+Ui(". Windows 권한이나 회사 정책을 확인해 주세요.", ". Check Windows permissions or company policy."));
            }
            for(int i=0;i<40;i++){
                if(FreshSensors(sensor,true))return;
                Thread.Sleep(250);
            }
            LogSetup("Sensor helper started, but no current temperature or clock sample.");
            throw new IOException(Ui("PawnIO 파일은 확인했지만 새 온도나 클럭 표본이 오지 않았어요. 설치 완료로 처리하지 않았어요.", "PawnIO files were found, but no fresh temperature or clock readings arrived. Sensor setup is not marked complete."));

        } finally { foreach(var f in locks)f.Dispose(); }
    }
    static void Install(string root,string menu,bool register,Action<string> progress=null,string desktop=null,Action<string> sensorNotice=null) {
        using(var one=new Mutex(false,@"Local\SwitchingBox.FullPilot.Installer.v2")) {
            bool held; try {held=one.WaitOne(0);} catch(AbandonedMutexException){held=true;}
            if(!held) throw new IOException(Ui("다른 설치 작업이 진행 중이에요.", "Another installation is already running."));
            try {InstallCore(root,menu,register,progress,desktop,sensorNotice);} finally {one.ReleaseMutex();}
        }
    }
    static bool ClearEmptyLegacy(string local,string id,string menu,string desktop,bool registry) {
        if(!new[]{"SwitchingBox.FullPilot.v3","SwitchingBox.FullPilot.v5","SwitchingBox.FullPilot.v6","SwitchingBox.FullPilot.v7"}.Contains(id))
            return false;
        string root=Path.Combine(local,id);
        Check(root);
        if(File.Exists(root)||(Directory.Exists(root)&&Directory.EnumerateFileSystemEntries(root).Any()))
            return false;
        string launch=Path.Combine(root,Launcher), maint=Path.Combine(root,Maint);
        if(Directory.Exists(root)) Directory.Delete(root,false);
        foreach(string title in new[]{"스위칭 박스 사내 검수판 v4","스위칭 박스 사내 검수판 v5","스위칭 박스 사내 검수판 v6","스위칭 박스 사내 검수판 v7"}) {
            DropLink(Path.Combine(menu,title+".lnk"),launch,"");
            DropLink(Path.Combine(menu,title+" 제거.lnk"),maint,"--remove");
        }
        DropDesktop(desktop,launch);
        if(desktop!=null) foreach(string title in new[]{"스위칭 박스 사내 검수판 v4","스위칭 박스 사내 검수판 v5","스위칭 박스 사내 검수판 v6","스위칭 박스 사내 검수판 v7"})
            for(int i=1;i<32;i++) DropLink(Path.Combine(desktop,title+(i==1?"":" ("+i+")")+".lnk"),launch,"");
        if(registry){
            string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+id;
            bool isOwned;
            using(var k=Registry.CurrentUser.OpenSubKey(key)){
                isOwned=k!=null && Same(k.GetValue("InstallLocation") as string,root) &&
                    Same(k.GetValue("UninstallString") as string,"\""+maint+"\" --remove");
            }
            if(isOwned) Registry.CurrentUser.DeleteSubKey(key,false);
        }
        return true;
    }
    static void InstallCore(string root,string menu,bool register,Action<string> progress,string desktop,Action<string> sensorNotice) {
        if(!IsX64())
            throw new IOException(Ui("이 앱은 64비트(x64) Windows용이에요.", "This app requires 64-bit (x64) Windows."));
        Check(root); Check(menu); if(desktop!=null) Check(desktop);
        string launch=Path.Combine(root,Launcher), maint=Path.Combine(root,Maint);
        bool reuseRoot=Directory.Exists(root);
        if(reuseRoot) {
            foreach(var entry in Directory.EnumerateFileSystemEntries(root)) {
                if(!Same(Path.GetFileName(entry),"Profile") || !Directory.Exists(entry))
                    throw new IOException(Ui("기존 앱 파일이 남아 있어 덮어쓰지 않았어요. 실행 중인 앱을 닫고 제거 상태를 확인해 주세요.", "Existing app files remain; nothing was overwritten. Close running apps and check the uninstall status."));
                Check(entry);
            }
        }
        if(File.Exists(root)||File.Exists(Link(menu,false))||File.Exists(Link(menu,true)))
            throw new IOException(Ui("이 버전이 이미 설치돼 있어요. 시작 메뉴에서 제거한 뒤 다시 설치해 주세요.", "This version is already installed. Uninstall it from the Start menu, then reinstall."));
        if (register) using(var existing=Registry.CurrentUser.OpenSubKey(UninstallKey))
            if(existing!=null) throw new IOException(Ui("이전 설치 기록이 남아 있어요. Windows 설정의 설치된 앱에서 스위칭 박스를 확인해 주세요.", "An earlier installation record remains. Check Switching Box in Windows Installed apps."));
        string stage=root+".stage-"+Guid.NewGuid().ToString("N");
        bool committed=false, keyCreated=false; var made=new System.Collections.Generic.List<string>(); var dirs=new System.Collections.Generic.List<string>();
        try {
            Directory.CreateDirectory(stage);
            using(var z=Payload()) {
                foreach(var entry in z.Entries) {
                    string p=ResolveEntry(stage,entry.FullName);
                    if(entry.Name.Length==0) continue;
                    for(var q=Path.GetDirectoryName(p);!Same(q,stage);q=Path.GetDirectoryName(q)) if(!dirs.Contains(q))dirs.Add(q);
                    Directory.CreateDirectory(Path.GetDirectoryName(p));
                    using(var input=entry.Open()) using(var output=new FileStream(p,FileMode.CreateNew,FileAccess.Write)) {made.Add(p); input.CopyTo(output);}
                }
            }
            if(register) {
                var update=progress??(_=>{});

                EnsureWebView(stage,update);
                var warn=sensorNotice??(_=>{});
                int code=ComponentRequest("install",update,LaunchComponentWorker);
                if(code!=0)warn(ComponentIssue(code,true));
            }
            // v25 must not clean earlier installations or shortcuts.
            if(!File.Exists(Path.Combine(stage,Launcher))) throw new IOException(Ui("스위칭 박스 실행 파일이 없어요.","Switching Box launcher is missing."));
            var maintCopy=Path.Combine(stage,Maint); File.Copy(Self,maintCopy,false); made.Add(maintCopy);
            var receipt=Path.Combine(stage,Marker); made.Add(receipt); File.WriteAllText(receipt,Marker);
            if(!reuseRoot) { RetrySharing(()=>Directory.Move(stage,root)); committed=true; }
            else {
                var installedPaths=new System.Collections.Generic.List<string>();
                var createdDirs=new System.Collections.Generic.List<string>();
                try {
                    foreach(var dir in dirs.OrderBy(x=>x.Length)) {
                        var dst=ResolveEntry(root,dir.Substring(stage.Length+1)); Check(dst);
                        if(Directory.Exists(dst)||File.Exists(dst)) throw new IOException(Ui("새 설치 파일의 경로가 기존 파일과 겹쳐요.", "The new installation path conflicts with existing files."));
                        Directory.CreateDirectory(dst); createdDirs.Add(dst);
                    }
                    foreach(var src in made) {
                        var dst=ResolveEntry(root,src.Substring(stage.Length+1)); Check(dst);
                        using(var input=File.OpenRead(src))
                        using(var output=new FileStream(dst,FileMode.CreateNew,FileAccess.Write)) {
                            installedPaths.Add(dst); input.CopyTo(output);
                        }
                    }
                } catch {
                    foreach(var p in installedPaths) File.Delete(p);
                    foreach(var p in createdDirs.OrderByDescending(x=>x.Length)) Empty(p);
                    throw;
                }
                committed=true;
                foreach(var p in made) File.Delete(p);
                foreach(var p in dirs.OrderByDescending(x=>x.Length)) Empty(p);
                Empty(stage);
            }
            MakeLink(Link(menu,false),launch,"",Path.Combine(root,"Owl.ico"));
            MakeLink(Link(menu,true),maint,"--remove",Path.Combine(root,"Owl.ico"));
            AddDesktop(desktop,launch,Path.Combine(root,"Owl.ico"));
            if(register) using(var k=Registry.CurrentUser.CreateSubKey(UninstallKey)) {
                keyCreated=true; k.SetValue("DisplayName",App); k.SetValue("DisplayVersion","2026.12.24.25");
                k.SetValue("DisplayIcon",launch); k.SetValue("InstallLocation",root);
                k.SetValue("UninstallString","\""+maint+"\" --remove"); k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
            }
        } catch {
            if(committed) {
                DropLink(Link(menu,false),launch,""); DropLink(Link(menu,true),maint,"--remove");
                if(progress!=null) progress(Ui("스위칭 박스 파일과 바로가기를 정리하는 중이에요…", "Managing Switching Box files and shortcuts…"));
                DropDesktop(desktop,launch);
                if(keyCreated) Registry.CurrentUser.DeleteSubKey(UninstallKey,false);
            }
            foreach(var p in made) File.Delete(committed?ResolveEntry(root,p.Substring(stage.Length+1)):p);
            foreach(var p in dirs.OrderByDescending(x=>x.Length)) Empty(committed?ResolveEntry(root,p.Substring(stage.Length+1)):p);
            Empty(committed?root:stage);
            throw;
        }
    }

    static void RetrySharing(Action action) {
        for(int attempt=0;;attempt++) {
            try {action();return;}
            catch(IOException e) {int code=e.HResult&65535; if((code!=32&&code!=33)||attempt>=9)throw; Thread.Sleep(200);}
        }
    }
    static string[] DesktopLinks(string desktop) {
        return Enumerable.Range(0,32).Select(i=>Path.Combine(desktop,i==0?App+".lnk":App+" ("+(i+1)+").lnk")).ToArray();
    }
    static void AddDesktop(string desktop,string launcher,string icon) {
        if(desktop==null) return;
        foreach(var path in DesktopLinks(desktop)) {
            if(File.Exists(path)||Directory.Exists(path)) continue;
            MakeLink(path,launcher,"",icon); return;
        }
        throw new IOException(Ui("바탕화면 바로가기 이름을 확보하지 못했어요.", "Could not reserve a desktop shortcut name."));
    }
    static void DropDesktop(string desktop,string launcher) {
        if(desktop==null) return;
        foreach(var path in DesktopLinks(desktop)) {
            if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) continue;
            DropLink(path,launcher,"");
        }
    }
    static string RunningMessage { get { return Ui("스위칭 박스가 켜져 있어요. 트레이의 부엉이 아이콘에서 완전히 종료한 뒤 다시 제거해 주세요. 아직 아무것도 지우지 않았어요.", "Switching Box is running. Exit completely from the owl icon in the system tray and try again. Nothing has been removed yet."); } }
    // The launcher ends right after start, so look at the libraries the running window keeps open.
    static bool AppInUse(string root) {
        foreach(var name in new[]{"Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll"}) {
            string p=Path.Combine(root,"WebView2",name); Check(p);
            if(!File.Exists(p)) continue;
            try { using(File.Open(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {} }
            catch(UnauthorizedAccessException) {return true;} catch(IOException) {return true;}
        }
        return false;
    }
    // Installers that this one may clean up after. Their copy inside the app folder is not our own file, but it is ours to remove.
    static readonly string[] EarlierSetups=new string[0];
    static bool OwnMaintenance(string maint) { string h=Sha(maint); return Same(h,Sha(Self))||EarlierSetups.Contains(h,StringComparer.OrdinalIgnoreCase); }
    static void LeaveFolder(string root) {
        string now=Path.GetFullPath(Environment.CurrentDirectory).TrimEnd('\\'), at=Path.GetFullPath(root).TrimEnd('\\');
        if(Same(now,at)||now.StartsWith(at+"\\",StringComparison.OrdinalIgnoreCase)) Environment.CurrentDirectory=Environment.SystemDirectory;
    }
    // An empty folder that another program still holds must not stop the rest of the removal.
    static bool EmptyOrKeep(string p) {
        try {RetrySharing(()=>Empty(p));return true;}
        catch(IOException e) {LogSetup("Empty folder kept: "+e.Message);} catch(UnauthorizedAccessException e) {LogSetup("Empty folder kept: "+e.Message);}
        return false;
    }
    static void Empty(string p) { if(Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p); }
    static void Remove(string root,string menu,string startup,bool register,string desktop=null,bool pawnRequested=false,Action pawnTest=null,Action<string> removalProgress=null) {
        Check(root); LeaveFolder(root);
        string launch=Path.Combine(root,Launcher), maint=Path.Combine(root,Maint);
        using(var one=new Mutex(false,@"Local\SwitchingBox.FullPilot.Installer.v2")) {
            bool held;
            try {held=one.WaitOne(0);} catch(AbandonedMutexException) {held=true;}
            if(!held) throw new IOException(Ui("다른 제거 작업이 진행 중이에요.", "Another uninstall is already running."));
            try {
                foreach(var p in Process.GetProcessesByName("OwlDashboard.Launcher")) using(p) {
                    try {if(Same(p.MainModule.FileName,launch)) throw new IOException(RunningMessage);}
                    catch(System.ComponentModel.Win32Exception){} catch(InvalidOperationException){}
                }
                if(AppInUse(root)) throw new IOException(RunningMessage);
                var files=new System.Collections.Generic.List<string>();
                var dirs=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using(var z=Payload()) foreach(var e in z.Entries) {
                    if(e.Name.Length==0) continue;
                    var p=ResolveEntry(root,e.FullName); Check(p); if(PayloadMatch(p,e)) files.Add(p);
                    for(var q=Path.GetDirectoryName(p);!Same(q,root);q=Path.GetDirectoryName(q)) dirs.Add(q);
                }
                Check(maint);
                string startupLink=Path.Combine(startup,"Switching Box - Night Optimization v20.lnk");
                Check(startupLink); Check(Link(menu,false)); Check(Link(menu,true));
                Action<string> progress=removalProgress??(_=>{});
                progress(Ui("스위칭 박스 제거 대상을 확인했어요…", "Verified the Switching Box uninstall targets…"));
                string sensorWarning=null, pawnWarning=null, stageWarning=null;
                if(register && (HasRegistration(root)||Owned(root)||files.Count>0)) {
                    int combined=ComponentRequest(pawnRequested?"remove-pawn":"remove",progress,LaunchComponentWorker);
                    if(combined>=11000 && combined<15000) {
                        stageWarning=Ui("제거 작업용 임시 폴더가 남아 있어요. 정리가 끝났는지 확인하지 못했어요.", "An uninstall temporary folder remains. Cleanup could not be confirmed.");
                        combined-=10000;
                    }
                    if(combined>=1000 && combined<5000) {
                        int sensorCode=(combined-1000)/100, pawnCode=combined%100;
                        if(sensorCode!=0)sensorWarning=Ui("스위칭 박스 본체는 제거됐어요. ", "Switching Box itself was removed. ")+SensorRemovalMessage(sensorCode);
                        if(pawnRequested)pawnWarning=PawnRemovalNotice(pawnCode);
                    } else if(combined!=0) {
                        sensorWarning=Ui("스위칭 박스 본체는 제거됐어요. ", "Switching Box itself was removed. ")+ComponentIssue(combined,false);
                    }
                } else if(pawnRequested && pawnTest!=null) {
                    try { pawnTest(); } catch(Exception problem){LogSetup("PawnIO isolated removal: "+problem.Message);}
                }
                progress(Ui("스위칭 박스 파일과 바로가기를 정리하는 중이에요…", "Managing Switching Box files and shortcuts…"));
                DropDesktop(desktop,launch);
                DropLink(startupLink,launch,"--startup"); DropLink(Link(menu,false),launch,""); DropLink(Link(menu,true),maint,"--remove");
                foreach(var p in files) RetrySharing(()=>File.Delete(p));
                if(File.Exists(maint) && OwnMaintenance(maint)) RetrySharing(()=>File.Delete(maint));
                if(Owned(root)) RetrySharing(()=>File.Delete(Path.Combine(root,Marker)));
                bool emptied=true;
                foreach(var p in dirs.OrderByDescending(x=>x.Length)) emptied&=EmptyOrKeep(p);
                emptied&=EmptyOrKeep(root);
                if(register && HasRegistration(root)) Registry.CurrentUser.DeleteSubKey(UninstallKey,false);
                progress(Ui("제거 결과를 확인하는 중이에요…", "Checking uninstall results…"));
                string folderWarning=emptied?null:Ui("앱은 제거됐어요. 빈 앱 폴더만 다른 프로그램이 쓰고 있어 남겨 뒀어요. 다시 설치하는 데는 문제가 없어요.", "The app was removed. An empty folder is still in use, so it was left in place. Reinstallation should not be affected.");
                if(register && (pawnWarning!=null || sensorWarning!=null || stageWarning!=null || folderWarning!=null)) MessageBox.Show(
                    String.Join("\r\n\r\n",new[]{sensorWarning,pawnWarning,stageWarning,folderWarning}.Where(m=>m!=null)),App,MessageBoxButtons.OK,MessageBoxIcon.Information);
                else if(register) MessageBox.Show(Ui("제거가 완료됐어요.", "Uninstall complete."),Ui(App,"Switching Box"),MessageBoxButtons.OK,MessageBoxIcon.Information);
            } finally { one.ReleaseMutex(); }
        }
    }

    // Called only on opt-in removal, after the official remover, never on installation.
    static bool PawnFilesGone() {
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string drivers=Path.Combine(win,@"System32\drivers"), store=Path.Combine(win,@"System32\DriverStore\FileRepository");
        return !Directory.EnumerateFiles(drivers,"PawnIO.sys").Any() &&
               !Directory.EnumerateDirectories(store,"pawnio.inf_*").Any();
    }
    static bool KnownPawnService() {
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) {
            if(k==null || !Object.Equals(k.GetValue("Type"),1)) return false;
            string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string raw=k.GetValue("ImagePath") as string;
            return RegisteredPawnFile(raw,win,p=>Same(p,Path.Combine(win,@"System32\drivers\PawnIO.sys")) ||
                (Same(Path.GetDirectoryName(Path.GetDirectoryName(p)),Path.Combine(win,@"System32\DriverStore\FileRepository")) &&
                Path.GetFileName(Path.GetDirectoryName(p)).StartsWith("pawnio.inf_",StringComparison.OrdinalIgnoreCase)));
        }
    }
    static int FinishPawnService() {
        if(!KnownPawnService() || !PawnFilesGone())return 1168;
        // Fixed administrative command; no user-supplied paths or service names.
        const string command=@"$ErrorActionPreference='Stop'
function Finish([scriptblock]$gone,[scriptblock]$config,[scriptblock]$control,[scriptblock]$delay) {
 if(!(& $gone)){return 1168}
 $q=& $control 'query'
 if($q -eq 1060){return 1060}
 if($q -eq 0){
  $cfg=& $config
  if(!$cfg -or !$cfg.Known){return 1168}
  if(!$cfg.Pending){
   $stop=& $control 'stop'
   if($stop -eq 1060){return 1060}
   if($stop -eq 1052){
    $cfg=& $config
    if(!$cfg -or !$cfg.Known -or !$cfg.Pending){return $stop}
   } elseif($stop -notin 0,1062,1072){return $stop}
   elseif($stop -ne 1072){
    if(!(& $gone)){return 1168}
    $cfg=& $config
    if(!$cfg -or !$cfg.Known){return 1168}
    if(!$cfg.Pending){
     $deleted=& $control 'delete'
     if($deleted -eq 1060){return 1060}
     if($deleted -notin 0,1072){return $deleted}
    }
   }
  }
 } elseif($q -ne 1072){return $q}
 for($i=0;$i -lt 12;$i++){
  $q=& $control 'query'
  if($q -eq 1060){return 1060}
  if($q -notin 0,1072){return $q}
  & $delay
 }
 return 1072
}
# Production entry: fixed service name, exact driver identity, no registry writes.
$w=[Environment]::GetFolderPath('Windows')
$sc=Join-Path ([Environment]::SystemDirectory) 'sc.exe'
$svc='HKLM:\SYSTEM\CurrentControlSet\Services\PawnIO'
$gone={ !(Get-ChildItem -LiteralPath (Join-Path $w 'System32\drivers') -Filter 'PawnIO.sys' -File -Force) -and !(Get-ChildItem -LiteralPath (Join-Path $w 'System32\DriverStore\FileRepository') -Filter 'pawnio.inf_*' -Directory -Force) }
$config={ $v=Get-ItemProperty -LiteralPath $svc -ErrorAction SilentlyContinue; if($v){ @{ Known=($v.Type -eq 1 -and $v.ImagePath -match '\A\\SystemRoot\\System32\\(?:drivers\\|DriverStore\\FileRepository\\pawnio\.inf_[a-z0-9_]+\\)PawnIO\.sys\z');Pending=($v.DeleteFlag -eq 1) } } }
$control={ param($verb) & $sc $verb PawnIO | Out-Null; $LASTEXITCODE }
exit (Finish $gone $config $control { Start-Sleep -Milliseconds 250 })";
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        string args="-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));
        using(var p=Process.Start(new ProcessStartInfo(ps,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
            if(p==null)return 31;
            if(!p.WaitForExit(15000))return 1460;
            LogSetup("PawnIO service follow-up exit="+p.ExitCode);
            return p.ExitCode;
        }
    }
    static void RemovePawnWithFallback(Func<int> official,Func<bool> remains,Func<int> cleanup,Func<bool> filesGone,Func<int> finishService) {
        string warning=Ui("PawnIO 서비스는 남아 있어요.", "The PawnIO service remains.");
        int code=official();
        if(code!=0 && code!=1060)throw new IOException(warning+Ui(" [공식 제거 ", " [Official removal ")+code+"]");
        if(!filesGone()) {
            int result=cleanup();
            if(result!=0 || !filesGone())throw new IOException(Ui("PawnIO 패키지 제거를 확인하지 못했어요. [패키지 확인 ", "Could not verify PawnIO package removal. [Package check ")+result+"]");
        }
        if(!remains())return;
        int service=finishService();
        if(service==1072)throw new IOException(Ui("PawnIO 드라이버는 재부팅 후에 완전히 제거됩니다. [서비스 확인 1072]", "PawnIO will be fully removed after restarting Windows. [Service check 1072]"));
        if(service!=1060)throw new IOException(Ui("PawnIO 드라이버 파일과 패키지는 제거됐지만 Windows 서비스 상태를 확인하지 못했어요. [서비스 확인 ", "PawnIO files and packages were removed, but Windows service state could not be verified. [Service check ")+service+"]");
    }

    // Only the opt-in uninstaller uses this read-only, elevated check.
    static int QueryPawnRemovalEvidence() {
        const string probe=@"$ErrorActionPreference='Stop'
function PackageState([int]$code,[string[]]$lines) {
 if($code -ne 0){return 12}
 if(-not ($lines | Where-Object { $_.Trim() } | Select-Object -First 1)){return 12}
 if($lines -match '^\s*[^:]+:\s*pawnio\.inf\s*$'){return 10}
 return 0
}
# Evidence probe, read-only.
try {
 $w=[Environment]::GetFolderPath('Windows')
 $sys=[Environment]::SystemDirectory
 $svc='HKLM:\SYSTEM\CurrentControlSet\Services\PawnIO'
 & (Join-Path $sys 'sc.exe') query PawnIO | Out-Null
 $status=$LASTEXITCODE
 $lines=@(& (Join-Path $sys 'pnputil.exe') /enum-drivers)
 $packages=PackageState $LASTEXITCODE $lines
 $found=$false
 foreach($location in @(@{Path='System32\drivers';Filter='PawnIO.sys'},@{Path='System32\DriverStore\FileRepository';Filter='pawnio.inf_*'})){
  try {
   if(Get-ChildItem -LiteralPath (Join-Path $w $location.Path) -Filter $location.Filter -Force -ErrorAction Stop | Select-Object -First 1){$found=$true}
  } catch {exit 12}
 }
 if($found -or $packages -eq 10){exit 10}
 if($status -eq 1072 -and $packages -eq 0){exit 11}
 if($status -eq 0){
  try {
   $cfg=Get-ItemProperty -LiteralPath $svc -ErrorAction Stop
   if($cfg.Type -ne 1 -or $cfg.ImagePath -notmatch '\A\\SystemRoot\\System32\\(?:drivers\\|DriverStore\\FileRepository\\pawnio\.inf_[a-z0-9_]+\\)PawnIO\.sys\z'){exit 12}
   if($cfg.DeleteFlag -eq 1 -and $packages -eq 0){exit 11}
  } catch {exit 12}
  if($packages -eq 0){exit 13}
 }
 if($packages -eq 0 -and $status -eq 1060){exit 0}
 exit 12
} catch {exit 12}";
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        string args="-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(probe));
        try {
            using(var p=Process.Start(new ProcessStartInfo(ps,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})) {
                if(p==null || !p.WaitForExit(15000)) return 12;
                LogSetup("PawnIO read-only post-removal evidence="+p.ExitCode);
                return p.ExitCode==0||p.ExitCode==10||p.ExitCode==11||p.ExitCode==13?p.ExitCode:12;
            }
        } catch(Exception e) { LogSetup("PawnIO evidence access: "+e.Message); return 12; }
    }
    static string PawnRemovalNotice(int status) {
        string appRemoved=Ui("스위칭 박스는 제거됐어요. ","Switching Box was removed. ");
        switch(status) {
            case 0: return null;
            case 10: return appRemoved+Ui("PawnIO 드라이버 파일 또는 패키지가 남아 있어요.", "PawnIO driver files or packages remain.");
            case 11: return appRemoved+Ui("PawnIO 드라이버는 재부팅 후에 완전히 제거됩니다.", "PawnIO will be fully removed after restarting Windows.");
            case 13: return appRemoved+Ui("PawnIO의 Windows 서비스 등록이 남아 있어요.", "The PawnIO Windows service registration remains.");
            default: return appRemoved+Ui("PawnIO 상태는 확인하지 못했어요.", "PawnIO status could not be verified.");
        }
    }
    static int AssessPawnRemoval(Func<int> probe,Func<int> packageCleanup,Func<int> finishService) {
        int state=probe();
        if(state==10) {
            packageCleanup();
            state=probe();
        }
        if(state==13) {
            finishService();
            state=probe();
        }
        return state;
    }
    static int RemovePawnInWorker(string tmp) {
        string candidate=Path.Combine(tmp,"PawnIO_setup.exe");
        try {
            using(var z=Payload()) {
                var entry=z.Entries.Single(e=>Same(e.FullName.Replace('/','\\'),@"SensorSetup\PawnIO_setup.exe"));
                using(var src=entry.Open()) using(var dst=File.Open(candidate,FileMode.CreateNew)) src.CopyTo(dst);
            }
            using(var frozen=new FileStream(candidate,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if(Sha(candidate)!="1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032" ||
                    !TrustedPublisher(candidate,"namazso.eu"))
                    throw new IOException(Ui("공식 PawnIO 제거 도구의 서명을 확인하지 못했어요.", "Could not verify the official PawnIO uninstaller signature."));
                int official;
                try { official=RunPawn(candidate,"-uninstall"); }
                catch(Exception e) { LogSetup("Official PawnIO removal not run: "+e.Message); return 12; }
                if(official!=0 && official!=1060) return QueryPawnRemovalEvidence();
                return AssessPawnRemoval(QueryPawnRemovalEvidence,
                    ()=>RemoveIdentifiedPawnPackage(_=>{}),FinishPawnService);
            }
        } finally { try {File.Delete(candidate);} catch(IOException){} catch(UnauthorizedAccessException){} } // ClearComponentStage tries again and reports.
    }
    static string SensorRemovalMessage(int code) {
        switch(code) {
            case 21: return Ui("센서 예약 작업을 확인하지 못했어요.", "Could not verify the sensor scheduled task.");
            case 22: return Ui("우리 앱의 센서 예약인지 확인하지 못해 건드리지 않았어요.", "The sensor task's ownership could not be confirmed, so it was left unchanged.");
            case 23: return Ui("센서 예약 작업을 없앴는지 확인하지 못했어요.", "Could not verify sensor scheduled task removal.");
            case 24: return Ui("센서 프로그램이 종료됐는지 확인하지 못했어요.", "Could not verify that the sensor process exited.");
            case 25: return Ui("센서 파일을 정리하지 못했어요. 사용 중인 파일이나 알 수 없는 파일이 남았을 수 있어요.", "Could not clean sensor files. In-use or unknown files may remain.");
            case 26: return Ui("센서 폴더 또는 예약 작업이 남아 있어요.", "A sensor folder or scheduled task remains.");
            case 27: return Ui("관리자 권한이 없어 센서 정리를 마치지 못했어요.", "Sensor cleanup requires administrator permission and was not completed.");
            case 28: return Ui("설치한 계정과 승인한 계정이 달라 센서 정리를 마치지 못했어요.", "The installation account differs from the approving account, so sensor cleanup did not complete.");
            default: return Ui("센서 정리를 완료했는지 확인하지 못했어요.", "Could not verify that sensor cleanup completed.");
        }
    }
    static string SensorStage(int code) {
        switch(code) {
            case 1:return Ui("센서 예약 작업을 확인하는 중이에요…", "Checking sensor scheduled task…");
            case 2:return Ui("스위칭 박스 센서 예약을 중지하고 삭제하는 중이에요…", "Stopping and removing the Switching Box sensor scheduled task…");
            case 3:return Ui("센서 프로그램이 종료됐는지 확인하는 중이에요…", "Checking that the sensor process exited…");
            case 4:return Ui("센서 파일과 폴더를 정리하는 중이에요…", "Cleaning sensor files and folders…");
            case 5:return Ui("센서 예약과 폴더가 없어졌는지 확인하는 중이에요…", "Checking sensor task and folder removal…");
            default:return null;
        }
    }
    static void RemoveSensorIfPresent(Action<string> progress) {
        string sid=WindowsIdentity.GetCurrent().User.Value;
        if(!System.Text.RegularExpressions.Regex.IsMatch(sid,@"\AS-1-[0-9]+(?:-[0-9]+)+\z"))throw new IOException(SensorRemovalMessage(28));
        string key="SwitchingBoxSensorProgress-"+Guid.NewGuid().ToString("N");
        string command;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("SensorRemoval.ps1"))
        using(var reader=new StreamReader(stream))command=reader.ReadToEnd();
        string[] libs;
        using(var archive=Payload()) libs=archive.Entries
            .Where(e=>e.FullName.Replace('\\','/').StartsWith("SensorSetup/ThermalLib/",StringComparison.OrdinalIgnoreCase)&&e.Name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))
            .Select(e=>e.Name).ToArray();
        if(libs.Length==0)throw new IOException(Ui("센서 구성 목록을 읽지 못했어요.", "Could not read the sensor component manifest."));
        command="$expectedSid='"+sid+"';$progressPipe='"+key+"';$allowedLibraries=@("+
            String.Join(",",libs.Select(n=>"'"+n.Replace("'","''")+"'"))+");\r\n"+command;
        var queue=new System.Collections.Concurrent.ConcurrentQueue<int>();
        using(var pipe=new System.IO.Pipes.NamedPipeServerStream(key,System.IO.Pipes.PipeDirection.In,1,
            System.IO.Pipes.PipeTransmissionMode.Byte,System.IO.Pipes.PipeOptions.Asynchronous)) {
            var ignored=System.Threading.Tasks.Task.Factory.StartNew(()=>{
                try {
                    pipe.WaitForConnection();
                    using(var reader=new StreamReader(pipe)) {
                        string s; while((s=reader.ReadLine())!=null) {
                            int stage;if(Int32.TryParse(s,out stage)&&stage>=1&&stage<=5)queue.Enqueue(stage);
                        }
                    }
                } catch(IOException){} catch(ObjectDisposedException){}
            });
            progress(Ui("센서 정리: Windows 관리자 승인 대기 중이에요…", "Sensor cleanup: waiting for Windows administrator approval…"));
            var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var args="-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));
            try {
                using(var p=Process.Start(new ProcessStartInfo(ps,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})) {
                    if(p==null)throw new IOException(SensorRemovalMessage(-1));
                    int phase;
                    while(!p.WaitForExit(100)){while(queue.TryDequeue(out phase))progress(SensorStage(phase));}
                    while(queue.TryDequeue(out phase))progress(SensorStage(phase));
                    LogSetup("Sensor removal worker exit="+p.ExitCode);
                    if(p.ExitCode!=0)throw new SensorCleanupException(p.ExitCode);
                }
            } catch(System.ComponentModel.Win32Exception e) {
                if(e.NativeErrorCode==1223)throw new IOException(Ui("Windows 관리자 승인이 취소되어 센서 구성은 남아 있어요.", "Administrator approval was canceled. Sensor components remain."),e);
                throw;
            }
        }
    }
    static bool IsAdministrator() {
        using(var id=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
    static int ComponentRequest(string mode,Action<string> progress,Func<string,Action<string>,int> launch) {
        if(mode!="install"&&mode!="remove"&&mode!="remove-pawn")throw new ArgumentException("Invalid component operation.");
        try {return launch(mode,progress);}
        catch(System.ComponentModel.Win32Exception e) {
            if(e.NativeErrorCode==1223)return 90;
            LogSetup("Component approval failed: "+e.NativeErrorCode);return 91;
        }
        catch(Exception e){LogSetup("Component worker: "+e.Message);return 91;}
    }
    static string ComponentIssue(int code,bool install) {
        if(code==90)return install?Ui("Windows 관리자 승인을 취소했어요. 센서를 연결하지 않았어요.", "Administrator approval was canceled. Sensors were not connected."):Ui("Windows 관리자 승인을 취소해 센서 구성과 선택한 드라이버는 정리하지 않았어요.", "Administrator approval was canceled. Sensor components and selected driver were not removed.");
        if(code==92)return Ui("설치한 계정과 관리자 승인을 한 계정이 달라 센서 구성을 변경하지 않았어요.", "The installation and administrator approval accounts differ. Sensor components were left unchanged.");
        if(code==93)return Ui("공식 PawnIO 설치를 확인하지 못해 센서 연결을 보류했어요. 재시작이 필요한 경우 Windows를 다시 시작한 뒤 시도해 주세요.", "Official PawnIO installation could not be verified. Sensor connection is paused. Restart Windows first if required.");
        if(code==95)return Ui("작업용 임시 폴더가 남아 있어요. 작업 기록을 확인해 주세요.", "A temporary work folder remains. Check the operation log.");
        if(code==94)return Ui("센서 예약 또는 새 온도·클럭 표본을 확인하지 못했어요.", "Could not verify the sensor task or fresh temperature/clock readings.");
        return Ui("관리자 작업을 완료하지 못했어요. 작업 기록을 확인해 주세요.", "The administrator operation did not complete. Check the operation log.");
    }
    static int LaunchComponentWorker(string mode,Action<string> progress) {
        string sid;
        using(var who=WindowsIdentity.GetCurrent())sid=who.User.Value;
        string key="SwitchingBoxComponent-"+Guid.NewGuid().ToString("N");
        string args="--component-worker "+mode+" "+sid+" "+key;
        var lines=new System.Collections.Concurrent.ConcurrentQueue<string>();
        Check(Self);
        using(var locked=new FileStream(Self,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var pipe=new System.IO.Pipes.NamedPipeServerStream(key,System.IO.Pipes.PipeDirection.In,1,
                System.IO.Pipes.PipeTransmissionMode.Byte,System.IO.Pipes.PipeOptions.Asynchronous)) {
            var listener=System.Threading.Tasks.Task.Factory.StartNew(()=>{
                try {
                    pipe.WaitForConnection();
                    using(var r=new StreamReader(pipe)) {string m;while((m=r.ReadLine())!=null)if(m.Length<480)lines.Enqueue(m);}
                } catch(IOException){} catch(ObjectDisposedException){}
            });
            progress(Ui("Windows 관리자 승인 대기 중이에요…", "Waiting for Windows administrator approval…"));
            var ps=new ProcessStartInfo(Self,args){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory};
            using(var p=Process.Start(ps)) {
                if(p==null)return 91;
                string message;
                while(!p.WaitForExit(100)){while(lines.TryDequeue(out message))progress(message);}
                while(lines.TryDequeue(out message))progress(message);
                LogSetup("Component worker "+mode+" exit="+p.ExitCode);
                return p.ExitCode;
            }
        }
    }
    static int ComponentWorker(string mode,string sid,string key) {
        if(!IsAdministrator())return 91;
        if(mode!="install"&&mode!="remove"&&mode!="remove-pawn")return 91;
        using(var who=WindowsIdentity.GetCurrent()) if(who.User.Value!=sid)return 92;
        if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"\ASwitchingBoxComponent-[a-f0-9]{32}\z"))return 91;
        int result=91;
        System.IO.Pipes.NamedPipeClientStream channel=null;StreamWriter writer=null;
        try {
            channel=new System.IO.Pipes.NamedPipeClientStream(".",key,System.IO.Pipes.PipeDirection.Out,System.IO.Pipes.PipeOptions.None,
                System.Security.Principal.TokenImpersonationLevel.Identification);
            channel.Connect(3000);
            writer=new StreamWriter(channel);writer.AutoFlush=true;
        } catch {if(channel!=null)channel.Dispose();channel=null;return 91;}
        Action<string> progress=m=>{try {writer.WriteLine(m);} catch(IOException){}};
        try {
            ClearOldStages(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),TimeSpan.FromMinutes(10));
            if(mode=="install") {
                string stage=CreateProtectedComponentStage();
                int code=0; bool stageClean;
                try {
                    PrepareTrustedSensorPayload(stage);
                    try {progress(Ui("공식 PawnIO 드라이버를 준비하는 중이에요…", "Preparing the official PawnIO driver…"));InstallPawn(stage,progress);}
                    catch(Exception e){LogSetup("PawnIO preparation: "+e.Message);code=93;}
                    if(code==0)try {ConnectSensors(stage,progress);}
                    catch(Exception e){LogSetup("Sensor startup: "+e.Message);code=94;}
                } finally {stageClean=ClearComponentStage(stage);}
                return code!=0?code:stageClean?0:95;
            }
            int sensorCode=0, pawnCode=0; bool clean=true;
            try {RemoveSensorIfPresent(progress);}
            catch(SensorCleanupException e){sensorCode=e.Code;LogSetup("Sensor cleanup: "+e.Message);}
            catch(Exception e){sensorCode=29;LogSetup("Sensor cleanup: "+e.Message);}
            if(mode=="remove-pawn" && (LegacySensorPresent()||LegacyAppPresent())) { pawnCode=12; }
            else if(mode=="remove-pawn") {
                progress(Ui("선택한 PawnIO 드라이버를 정리하는 중이에요…", "Cleaning the selected PawnIO driver…"));
                string stage=null;
                try {stage=CreateProtectedComponentStage();pawnCode=RemovePawnInWorker(stage);}
                catch(Exception e){pawnCode=12;LogSetup("PawnIO optional removal: "+e.Message);}
                finally{if(stage!=null){progress(Ui("제거 작업용 임시 폴더를 확인하는 중이에요…", "Checking temporary uninstall folder…"));clean=ClearComponentStage(stage);}}
            }
            result=RemovalResult(sensorCode,pawnCode,clean);return result;
        } catch(Exception e){LogSetup("Component stage: "+e.Message);return result;}
        finally {if(writer!=null)writer.Dispose();else if(channel!=null)channel.Dispose();}
    }
    sealed class SensorCleanupException : IOException {
        public readonly int Code;
        public SensorCleanupException(int code) : base(SensorRemovalMessage(code)){ Code=code>=21&&code<=28?code:29; }
    }
    static string CreateProtectedComponentStage() {
        string parent=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Check(parent);
        string dir=Path.Combine(parent,"SwitchingBox.ComponentStage.v25-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Protected stage collision.");
        var admins=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
        var system=new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null);
        var acl=new System.Security.AccessControl.DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);acl.SetOwner(admins);
        foreach(var owner in new[]{admins,system})acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(owner,
            System.Security.AccessControl.FileSystemRights.FullControl,
            System.Security.AccessControl.InheritanceFlags.ContainerInherit|System.Security.AccessControl.InheritanceFlags.ObjectInherit,
            System.Security.AccessControl.PropagationFlags.None,System.Security.AccessControl.AccessControlType.Allow));
        Directory.CreateDirectory(dir,acl);
        Check(dir);
        var info=Directory.GetAccessControl(dir);
        if(!info.AreAccessRulesProtected || !admins.Equals(info.GetOwner(typeof(SecurityIdentifier))))
            throw new IOException("Protected stage access could not be verified.");
        var rules=info.GetAccessRules(true,true,typeof(SecurityIdentifier)).OfType<System.Security.AccessControl.FileSystemAccessRule>();
        if(rules.Any(r=>r.AccessControlType==System.Security.AccessControl.AccessControlType.Allow &&
             !admins.Equals(r.IdentityReference)&&!system.Equals(r.IdentityReference)))
            throw new IOException("Unexpected protected stage access.");
        return dir;
    }
    static void PrepareTrustedSensorPayload(string stage) {
        using(var z=Payload())foreach(var e in z.Entries) {
            if(e.Name.Length==0||!e.FullName.Replace('\\','/').StartsWith("SensorSetup/",StringComparison.Ordinal))continue;
            string path=ResolveEntry(stage,e.FullName);Check(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var input=e.Open())using(var output=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
        }
    }
    static bool ConfirmedAbsent(string path) {
        try {File.GetAttributes(path);return false;}
        catch(FileNotFoundException){return true;}
        catch(DirectoryNotFoundException){return true;}
    }
    static bool ClearComponentStage(string dir) {
        return ClearComponentStageAt(dir, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
    }
    static bool ClearComponentStageAt(string dir,string parent) {
        try {
            dir=Path.GetFullPath(dir);
            if(!Same(Path.GetDirectoryName(dir),Path.GetFullPath(parent)) ||
               !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),@"\ASwitchingBox\.ComponentStage\.v25-[a-f0-9]{32}\z"))return false;
            Check(dir);
            if(ConfirmedAbsent(dir))return true;
            var sensor=Path.Combine(dir,"SensorSetup");
            var lib=Path.Combine(sensor,"ThermalLib");
            Check(sensor);Check(lib);
            var list=new System.Collections.Generic.List<string>{Path.Combine(dir,"PawnIO_setup.exe")};
            using(var z=Payload())foreach(var e in z.Entries)
                if(e.Name.Length!=0&&e.FullName.Replace('\\','/').StartsWith("SensorSetup/",StringComparison.Ordinal))
                    list.Add(ResolveEntry(dir,e.FullName));
            foreach(var p in list)Check(p);
            // A virus scan or a process that has just ended can hold a file for a moment. Wait up to about five seconds.
            string last=null;
            for(int attempt=0;attempt<20;attempt++) {
                if(attempt>0)Thread.Sleep(250);
                try {
                    foreach(var p in list) {
                        try {File.Delete(p);}
                        catch(DirectoryNotFoundException){if(!ConfirmedAbsent(p))throw;}
                    }
                    Empty(lib);Empty(sensor);Empty(dir);
                    if(ConfirmedAbsent(dir))return true;
                    last="directory still exists";
                    if(Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories).Any(f=>!list.Contains(f,StringComparer.OrdinalIgnoreCase)))break;
                } catch(IOException e){last=e.Message;} catch(UnauthorizedAccessException e){last=e.Message;}
            }
            LogSetup("Protected stage cleanup: "+last+": "+dir+" | left: "+String.Join(", ",Directory.EnumerateFileSystemEntries(dir,"*",SearchOption.AllDirectories).Select(f=>f.Substring(dir.Length+1)).Take(12)));
        } catch(Exception e){LogSetup("Protected stage cleanup: "+e.Message);}
        return false;
    }
    // Stages left by an earlier run. Only our exact folder names and known files; anything else stays.
    static void ClearOldStages(string parent,TimeSpan age) {
        try {
            foreach(var dir in Directory.GetDirectories(parent,"SwitchingBox.ComponentStage.v25-*"))
                if(DateTime.UtcNow-Directory.GetCreationTimeUtc(dir)>age) LogSetup("Earlier stage cleared="+ClearComponentStageAt(dir,parent)+": "+dir);
        } catch(IOException e){LogSetup("Earlier stage: "+e.Message);} catch(UnauthorizedAccessException e){LogSetup("Earlier stage: "+e.Message);}
    }
    static int RemovalResult(int sensor,int pawn,bool clean) {
        return (clean?1000:11000)+sensor*100+pawn;
    }
    static void VerifyComponentStageCleanup(string qa) {
        var dir=Path.Combine(qa,"SwitchingBox.ComponentStage.v25-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var tool=Path.Combine(dir,"PawnIO_setup.exe");
        File.WriteAllText(tool,"QA fixture");
        if(!ClearComponentStageAt(dir,qa)||!ConfirmedAbsent(dir)||!ClearComponentStageAt(dir,qa))
            throw new Exception("minimal and already absent");
        Directory.CreateDirectory(dir);PrepareTrustedSensorPayload(dir);
        if(!ClearComponentStageAt(dir,qa)||!ConfirmedAbsent(dir))throw new Exception("full");
        var sensor=Path.Combine(dir,"SensorSetup");Directory.CreateDirectory(sensor);
        File.WriteAllText(Path.Combine(sensor,"LibreHardwareMonitor-LICENSE.txt"),"QA partial");
        if(!ClearComponentStageAt(dir,qa)||!ConfirmedAbsent(dir))throw new Exception("partial");
        Directory.CreateDirectory(dir);
        var foreign=Path.Combine(dir,"unknown.txt");File.WriteAllText(foreign,"keep");
        if(ClearComponentStageAt(dir,qa)||File.ReadAllText(foreign)!="keep"||
           ClearComponentStageAt(dir,Path.Combine(qa,"Other")))throw new Exception("unknown or outside");
        File.Delete(foreign);
        using(var locked=File.Open(tool,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            if(ClearComponentStageAt(dir,qa)||ConfirmedAbsent(dir))throw new Exception("locked");
        if(!ClearComponentStageAt(dir,qa)||!ConfirmedAbsent(dir))throw new Exception("retry after lock");
        foreach(var share in new[]{FileShare.None,FileShare.Delete}) {
            Directory.CreateDirectory(dir);
            var held=File.Open(tool,FileMode.CreateNew,FileAccess.Write,share);
            var release=new Thread(()=>{Thread.Sleep(900);held.Dispose();}); release.Start();
            bool cleared=ClearComponentStageAt(dir,qa); release.Join();
            if(!cleared||!ConfirmedAbsent(dir))throw new Exception("short lock");
        }
        Directory.CreateDirectory(dir);File.WriteAllText(tool,"old");
        ClearOldStages(qa,TimeSpan.FromMinutes(10)); if(ConfirmedAbsent(dir))throw new Exception("current stage swept");
        ClearOldStages(qa,TimeSpan.FromSeconds(-1)); if(!ConfirmedAbsent(dir))throw new Exception("earlier stage left");
        if(RemovalResult(0,0,true)!=1000||RemovalResult(0,11,true)!=1011||
           RemovalResult(25,11,false)!=13511)throw new Exception("independent cleanup and reboot code");
    }
    static void Verify(string receipt) {
        foreach(string mode in new[]{"install","remove","remove-pawn"}) {
            int count=0;
            int result=ComponentRequest(mode,_=>{},(m,p)=>{
                if(m!=mode)throw new Exception("wrong component request");count++;return 0;
            });
            if(result!=0||count!=1)throw new Exception("component approval not singular");
            count=0;
            result=ComponentRequest(mode,_=>{},(m,p)=>{count++;throw new System.ComponentModel.Win32Exception(1223);});
            if(result!=90||count!=1||!ComponentIssue(result,mode=="install").Contains("취소"))throw new Exception("redid denied elevation");
        }
        var sequence=new System.Collections.Generic.List<string>();
        EnsurePawn(()=>true,()=>true,m=>{sequence.Add(m);return 0;},_=>{}); if(sequence.Count!=0)throw new Exception("existing driver changed");
        bool refused=false; try{EnsurePawn(()=>true,()=>false,m=>{sequence.Add(m);return 0;},_=>{});}catch(IOException){refused=true;} if(!refused||sequence.Count!=0)throw new Exception("ambiguous driver changed");
        bool present=false; EnsurePawn(()=>present,()=>present,m=>{sequence.Add(m);present=true;return 0;},_=>{}); if(String.Join(",",sequence)!="-install")throw new Exception("missing driver flow"); sequence.Clear();
        bool state=true;
        RefreshPawn(()=>state,()=>state,mode=>{sequence.Add(mode);state=mode=="-install";return 0;},_=>{});
        if(String.Join(",",sequence)!="-uninstall,-install")throw new Exception("driver refresh order");
        sequence.Clear(); state=false;
        RefreshPawn(()=>state,()=>state,mode=>{sequence.Add(mode);state=true;return 0;},_=>{});
        if(String.Join(",",sequence)!="-install")throw new Exception("missing driver sequence");
        sequence.Clear(); state=true;
        bool stopped=false;
        try {RefreshPawn(()=>state,()=>state,mode=>{sequence.Add(mode);return 3010;},_=>{});}
        catch(IOException){stopped=true;}
        if(!stopped||String.Join(",",sequence)!="-uninstall")throw new Exception("install despite uninstall pending");
        sequence.Clear(); state=true;
        RefreshPawn(()=>state,()=>state,mode=>{sequence.Add(mode);if(mode=="-install")state=true;return 0;},_=>{},()=>{sequence.Add("windows");state=false;return 0;});
        if(String.Join(",",sequence)!="-uninstall,windows,-install")throw new Exception("residual driver recovery order");
        stopped=false; sequence.Clear(); state=true;
        try{RefreshPawn(()=>state,()=>state,mode=>{sequence.Add(mode);return 0;},_=>{},()=>{sequence.Add("windows");return 5;});}
        catch(IOException){stopped=true;}
        if(!stopped||String.Join(",",sequence)!="-uninstall,windows")throw new Exception("unsafe retry after refusal");
        foreach(int initial in new[]{0,10,11,12,13}) {
            int reads=0, packages=0, services=0;
            int next=AssessPawnRemoval(()=>{reads++;return reads==1?initial:0;},()=>{packages++;return 0;},()=>{services++;return 1060;});
            if(packages!=(initial==10?1:0)||services!=(initial==13?1:0)||
               reads!=(initial==10||initial==13?2:1)||
               next!=(initial==10||initial==13?0:initial))throw new Exception("Incorrect independent removal evidence routing");
        }
        if(PawnRemovalNotice(0)!=null || !PawnRemovalNotice(10).Contains("남아 있어요") ||
           !PawnRemovalNotice(11).Contains("재부팅 후에 완전히 제거됩니다") || !PawnRemovalNotice(12).Contains("확인하지 못했어요") ||
           !PawnRemovalNotice(13).Contains("등록이 남아"))throw new Exception("Incorrect user-visible PawnIO result");
        if(!SensorRemovalMessage(25).Contains("파일")||!SensorRemovalMessage(27).Contains("관리자")||
           !SensorStage(3).Contains("종료")||!SensorStage(5).Contains("확인")||SensorStage(0)!=null)
            throw new Exception("Incorrect sensor removal feedback");
        using(var ui=new Screen(true,true)) {
            var bar=ui.Controls.OfType<ProgressBar>().Single();
            if(bar.Style!=ProgressBarStyle.Marquee || bar.Bottom>=ui.Controls.OfType<Button>().Min(b=>b.Top))
                throw new Exception("Removal progress overlaps actions");
        }
        int fallbackCalls=0, serviceCalls=0;
        Func<int> cleanup=()=>{fallbackCalls++;return 0;};
        Func<int> complete=()=>{serviceCalls++;return 1060;};
        RemovePawnWithFallback(()=>0,()=>false,cleanup,()=>true,complete);
        if(fallbackCalls!=0 || serviceCalls!=0)throw new Exception("clean uninstall touched DriverStore or service");
        bool filesLeft=true;
        RemovePawnWithFallback(()=>0,()=>true,()=>{fallbackCalls++;filesLeft=false;return 0;},()=>!filesLeft,complete);
        if(fallbackCalls!=1||serviceCalls!=1||filesLeft)throw new Exception("uninstall missed service after package cleanup");
        foreach(int code in new[]{5,3010,0}) {
            bool rejectedCleanup=false;
            try {RemovePawnWithFallback(()=>0,()=>true,()=>code,()=>false,complete);}catch(IOException){rejectedCleanup=true;}
            if(!rejectedCleanup || serviceCalls!=1)throw new Exception("service touched while driver state unsafe");
        }
        foreach(int status in new[]{5,1072,1460,1168}) {
            bool warned=false;
            try {RemovePawnWithFallback(()=>0,()=>true,cleanup,()=>true,()=>status);}
            catch(IOException e){warned=status==1072 ? e.Message.Contains("재부팅 후에 완전히 제거됩니다") : e.Message.Contains("상태를 확인하지 못했어요");}
            if(!warned || fallbackCalls!=1)throw new Exception("pending or denied was not distinguished");
        }
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if(!RegisteredPawnFile(@"\SystemRoot\System32\drivers\PawnIO.sys",windows,_=>true) ||
           RegisteredPawnFile(@"\SystemRoot\System32\drivers\PawnIO.sys",windows,_=>false) ||
           RegisteredPawnFile(@"C:\Temp\PawnIO.sys",windows,_=>true) ||
           RegisteredPawnFile(null,windows,_=>true)) throw new Exception("PawnIO state detection");
        using(var form=new Screen(true,true)){ var opt=form.Controls.OfType<CheckBox>().Single(); if(opt.Checked||!opt.Enabled) throw new Exception("unsafe default"); }
        var qa=Path.Combine(Path.GetTempPath(),"SwitchingBoxSetup-QA-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(qa);
        VerifyComponentStageCleanup(qa);
        var root=Path.Combine(qa,"App"); var menu=Path.Combine(qa,"Menu"); Directory.CreateDirectory(menu);
        var startup=Path.Combine(qa,"Startup"); Directory.CreateDirectory(startup);
        var desktop=Path.Combine(qa,"Desktop"); Directory.CreateDirectory(desktop);
        string report=Path.Combine(qa,"기존 보고서.txt"); File.WriteAllText(report,"keep");
        var old=Path.Combine(startup,"Switching Box - Night Optimization v20.lnk"); var foreign=Path.Combine(Environment.SystemDirectory,"notepad.exe");
        MakeLink(old,foreign,"--startup",foreign);
        Install(root,menu,false,null,desktop);
        if(!MatchesLink(Link(menu,false),Path.Combine(root,Launcher),"")
            ||!MatchesLink(Link(menu,true),Path.Combine(root,Maint),"--remove")
            ||!MatchesLink(old,foreign,"--startup")) throw new Exception("install links");
        using(var z=Payload()) using(var sha=System.Security.Cryptography.SHA256.Create()) {
            foreach(var e in z.Entries) {
                if(e.Name.Length==0) continue;
                byte[] original; using(var src=e.Open()) original=sha.ComputeHash(src);
                using(var installed=File.OpenRead(ResolveEntry(root,e.FullName))) if(!original.SequenceEqual(sha.ComputeHash(installed))) throw new Exception("mismatch "+e.FullName);
            }
        }
        if(!MatchesLink(Path.Combine(desktop,App+".lnk"),Path.Combine(root,Launcher),"")) throw new Exception("missing desktop link");
        int visits=0;
        RetrySharing(()=>{ if(++visits<3) throw new IOException("mock sharing",unchecked((int)0x80070020)); });
        if(visits!=3) throw new Exception("sharing recovery");
        bool rejected=false;
        try {Install(root,menu,false);} catch(IOException){rejected=true;}
        if(!rejected) throw new Exception("duplicate install allowed");
        rejected=false;
        using(File.Open(Path.Combine(root,@"WebView2\Microsoft.Web.WebView2.Core.dll"),FileMode.Open,FileAccess.Read,FileShare.Read)) {
            try {Remove(root,menu,startup,false,desktop);} catch(IOException e){rejected=e.Message==RunningMessage;}
        }
        if(!rejected||!File.Exists(Path.Combine(root,Launcher))||!File.Exists(Path.Combine(root,"Dashboard.html"))||!File.Exists(Link(menu,false))||!Owned(root)) throw new Exception("removal touched a running app");
        File.Delete(Path.Combine(root,Marker)); File.Delete(Path.Combine(root,"Dashboard.html"));
        int removals=0; Remove(root,menu,startup,false,desktop,false,()=>removals++); if(removals!=0)throw new Exception("default removed shared driver");
        if(Directory.Exists(root)||File.Exists(Link(menu,false))||File.Exists(Link(menu,true))
            ||!MatchesLink(old,foreign,"--startup")||File.ReadAllText(report)!="keep") throw new Exception("preservation");
        if(Directory.EnumerateFileSystemEntries(desktop).Any()) throw new Exception("owned desktop link remained");
        File.Delete(old); var legacy=Path.Combine(desktop,App+".lnk"); MakeLink(legacy,foreign,"",foreign);
        Install(root,menu,false,null,desktop); MakeLink(old,Path.Combine(root,Launcher),"--startup",Path.Combine(root,"Owl.ico"));
        if(!MatchesLink(Path.Combine(desktop,App+" (2).lnk"),Path.Combine(root,Launcher),"")||!MatchesLink(legacy,foreign,"")) throw new Exception("desktop conflict");
        Remove(root,menu,startup,false,desktop,true,()=>removals++); if(removals!=1)throw new Exception("explicit driver removal missing"); if(!MatchesLink(legacy,foreign,"")||Directory.EnumerateFileSystemEntries(desktop).Count()!=1) throw new Exception("foreign desktop changed"); File.Delete(legacy); Empty(desktop);
        if(File.Exists(old)||Directory.Exists(root)) throw new Exception("owned startup cleanup");
        Remove(root,menu,startup,false);
        Install(root,menu,false);
        var unknown=Path.Combine(root,"LeaveThis.txt"); File.WriteAllText(unknown,"foreign");
        Remove(root,menu,startup,false,null,true,()=>{throw new IOException("mock shared device rejection");});
        if(File.Exists(Path.Combine(root,Launcher))||File.ReadAllText(unknown)!="foreign")
            throw new Exception("optional failure blocked app cleanup or touched unknown file");
        File.Delete(unknown); Empty(root); Install(root,menu,false); Remove(root,menu,startup,false);
        rejected=false;
        try {ResolveEntry(root,@"..\outside.txt");} catch(InvalidDataException){rejected=true;}
        if(!rejected) throw new Exception("archive path escape allowed");
        string residue=Path.Combine(qa,"SwitchingBox.FullPilot.v3");
        Directory.CreateDirectory(residue);
        string orphan=Path.Combine(menu,"스위칭 박스 사내 검수판 v4 제거.lnk");
        MakeLink(orphan,Path.Combine(residue,Maint),"--remove",foreign);
        if(!ClearEmptyLegacy(qa,"SwitchingBox.FullPilot.v3",menu,null,false)||Directory.Exists(residue)||File.Exists(orphan))
            throw new Exception("orphan cleanup");
        Directory.CreateDirectory(residue);
        string keep=Path.Combine(residue,"do-not-delete.txt"); File.WriteAllText(keep,"keep old");
        if(ClearEmptyLegacy(qa,"SwitchingBox.FullPilot.v3",menu,null,false)||!File.Exists(keep))
            throw new Exception("legacy with data was removed");
        File.Delete(keep); Empty(residue);
        // As started from the Start menu: the working folder is the app folder.
        string before=Environment.CurrentDirectory;
        foreach(string at in new[]{root,Path.Combine(root,"WebView2")}) {
            Install(root,menu,false); Environment.CurrentDirectory=at; Remove(root,menu,startup,false);
            if(Directory.Exists(root)||File.Exists(Link(menu,true))) throw new Exception("removal held its own folder");
        }
        Environment.CurrentDirectory=before;
        // Another program sits in the folder: everything but the empty folder goes, and a new installation still works.
        Install(root,menu,false);
        using(var other=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"ping.exe"),"-n 60 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root})) {
            try {
                Remove(root,menu,startup,false);
                if(!Directory.Exists(root)||Directory.EnumerateFileSystemEntries(root).Any()||File.Exists(Link(menu,false))) throw new Exception("held folder removal");
                Install(root,menu,false);
            } finally {other.Kill();other.WaitForExit();}
        }
        Remove(root,menu,startup,false); if(Directory.Exists(root)) throw new Exception("reinstalled app remained");
        // The copy left by an unknown program is not ours.
        Install(root,menu,false); string maintenance=Path.Combine(root,Maint); File.WriteAllText(maintenance,"foreign"); Remove(root,menu,startup,false);
        if(File.ReadAllText(maintenance)!="foreign") throw new Exception("foreign maintenance removed"); File.Delete(maintenance); Empty(root);
        Install(root,menu,false); Remove(root,menu,startup,false);
        var profile=Path.Combine(root,"Profile");
        Directory.CreateDirectory(profile); var preference=Path.Combine(profile,"keep.txt"); File.WriteAllText(preference,"profile");
        Install(root,menu,false);
        if(!File.Exists(Path.Combine(root,Launcher))||File.ReadAllText(preference)!="profile")throw new Exception("profile-only reinstall");
        Remove(root,menu,startup,false);
        if(File.Exists(Path.Combine(root,Launcher))||File.Exists(Path.Combine(root,Maint))||File.Exists(Path.Combine(root,Marker))||
           File.Exists(Link(menu,false))||File.Exists(Link(menu,true))||File.ReadAllText(preference)!="profile")
            throw new Exception("installed app residue or profile lost");
        Install(root,menu,false); Remove(root,menu,startup,false);
        File.Delete(preference); Empty(profile); Empty(root);
        File.Delete(report); Empty(menu); Empty(startup); Empty(qa);
        File.WriteAllText(receipt,"PASS: profile-only reinstall and preserved profile; uninstall residue fallback, refusal and restart; service only after confirmed package absence, pending not success; residue fallback and refusal; official uninstall then install; absent entry installs directly; restart request stops; empty legacy cleanup; nonempty legacy preserved; reinstall; missing marker and partial removal; repeat removal; optional failure independence; unknown files preserved; PawnIO missing/residual/file detection; default unchecked and opt-in routing; install and payload hashes; GUI and desktop links; desktop collision and ownership; duplicate install refusal; removal; owned startup cleanup; foreign startup and reports preserved; path traversal rejected; protected stage minimal full partial absent; protected stage locked unknown outside root preserved; cleanup and reboot results independent; removal refused while the app is open; removal started inside the app folder; folder held by another program; short stage lock and earlier stage cleanup; foreign maintenance file preserved.");
    }
}