using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
internal static class NightControlRoomLive {
 [STAThread] private static void Main(string[] args) {
  try {
   string root=AppDomain.CurrentDomain.BaseDirectory;
   string host=Path.Combine(root,"Start-OwlDashboard.ps1");
   string powershell=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
   if(!File.Exists(host)||!File.Exists(powershell))throw new FileNotFoundException("Observation build files not found.");
   bool startup=args.Length==1 && args[0]=="--startup";
   if(args.Length!=0 && !startup)return;
   var info=new ProcessStartInfo(powershell,"-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -STA -WindowStyle Hidden -File \""+host+"\" -NightObserve"+(startup?" -NightObserveStartup":""));
   info.UseShellExecute=false;info.CreateNoWindow=true;info.WorkingDirectory=Path.GetDirectoryName(host);
   Process.Start(info);
  }catch(Exception e){MessageBox.Show(e.Message,"Switching Box");}
 }
}