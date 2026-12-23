
$script:sbProcWorker=$null
$script:sbProcJob=$null
$script:sbProcNext=[datetime]::MinValue
$script:sbProcCode={
 if(!('SbProcFront' -as [type])){
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SbProcFront {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint id);
 public static uint Id(){uint id; GetWindowThreadProcessId(GetForegroundWindow(),out id);return id;}
}
'@
 }
 $started=[datetimeoffset]::UtcNow.ToUnixTimeMilliseconds();$front=[SbProcFront]::Id()
 $list=[Diagnostics.Process]::GetProcesses()
 $rows=@(foreach($p in $list){
  try{
   if($p.Id -le 0 -or $p.SessionId -ne $args[0]){continue}
   $birth=$p.StartTime.ToUniversalTime().Ticks.ToString([Globalization.CultureInfo]::InvariantCulture)
   $priority=$null;try{$priority=[string]$p.PriorityClass}catch{}
   @{pid=$p.Id;birth=$birth;app=$p.ProcessName;cpuMs=$p.TotalProcessorTime.TotalMilliseconds;mem=$p.WorkingSet64;priority=$priority}
  }catch{}finally{$p.Dispose()}
 })
 if($front -ne [SbProcFront]::Id()){$front=0}
 @{ts=$started;front=$front;cores=[Environment]::ProcessorCount;rows=$rows}
}.ToString()
function Update-SbProcesses{
 if($script:sbProcJob -and $script:sbProcJob.IsCompleted){
  try{
   $data=@($script:sbProcWorker.EndInvoke($script:sbProcJob))[0]
   if($data -and (!$NightObserve -or $script:collecting) -and $form.Visible -and $form.WindowState -ne 'Minimized'){
    $acts=@($script:owlRows.ToArray() | Where-Object {$_.detail.key -and $_.kind -in 'applied','restored'} | Select-Object -Last 60)
    $script:rowIconAllowed=@{}
    foreach($row in $data.rows){$key=([string]$row.pid+':'+[string]$row.birth);$script:rowIconAllowed[$key]=@{key=$key;pid=$row.pid;birth=$row.birth}}
    Send-Owl @{processOverview=$data;processActions=$acts}
   }
  }catch{}
  finally{$script:sbProcJob=$null}
 }
 if(($NightObserve -and !$script:collecting) -or $script:sbProcJob -or [datetime]::UtcNow -lt $script:sbProcNext -or !$form.Visible -or $form.WindowState -eq 'Minimized'){return}
 $script:sbProcNext=[datetime]::UtcNow.AddSeconds(3)
 try{
  if(!$script:sbProcWorker){$script:sbProcWorker=[PowerShell]::Create()}
  $script:sbProcWorker.Commands.Clear()
  [void]$script:sbProcWorker.AddScript($script:sbProcCode).AddArgument([Diagnostics.Process]::GetCurrentProcess().SessionId)
  $script:sbProcJob=$script:sbProcWorker.BeginInvoke()
 }catch{}
}
