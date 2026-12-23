
using System;
using System.IO;
using System.Management.Automation;
internal static class SensorHost {
 [STAThread] static int Main(){
  try {
   // This process only: allow our local script on a default Windows. Group policy still takes precedence.
   Environment.SetEnvironmentVariable("PSExecutionPolicyPreference","RemoteSigned");
   var script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Write-SensorSnapshot.ps1");
   using (var ps=PowerShell.Create()){
    ps.AddCommand(script);
    ps.Invoke();
    return ps.HadErrors ? 1 : 0;
   }
  } catch { return 1; }
 }
}
