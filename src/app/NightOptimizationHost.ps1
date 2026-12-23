$script:nightOptState='starting';$script:nightOptSent=0;$script:nightOptStopRequested=$false
function Publish-NightOpt([string]$State){
 if($script:nightOptState -ne $State){$script:nightOptState=$State;Send-Owl @{nightOptState=$State}}
}
function Start-NightOpt{
 if($NightObserveVerify){Publish-NightOpt 'off';return};if(!$script:collecting){Publish-NightOpt 'failed';return}
 try{
  $older=[Threading.EventWaitHandle]::OpenExisting('Local\SwitchingBox.ShowDashboard.v2')
  $older.Dispose()
  Send-Owl @{nightOptState='failed';nightOptMessage='이전 스위칭 박스를 완전히 종료한 뒤 켜 주세요.'}
  $script:nightOptState='failed'
  return
 }catch [Threading.WaitHandleCannotBeOpenedException]{}
 if($script:autoCpuProc -and !$script:autoCpuProc.HasExited){Send-Owl @{nightOptState=$script:nightOptState};return}
 if($script:autoCpuProc){$script:autoCpuProc.Dispose();$script:autoCpuProc=$null}
 try{
  $dir=Join-Path ([IO.Path]::GetTempPath()) ('SwitchingBox-NightOpt-v24-'+[guid]::NewGuid().ToString('N'))
  [void][IO.Directory]::CreateDirectory($dir)
  $worker=Join-Path $PSScriptRoot 'AutoCpuObserve.ps1'
  $owner=[Diagnostics.Process]::GetCurrentProcess()
  try{$args=('-NoProfile -NonInteractive -Mta -File "{0}" -Owner {1} -OwnerStart {2} -Run "{3}"' -f $worker,$owner.Id,$owner.StartTime.ToUniversalTime().Ticks,$dir)}finally{$owner.Dispose()}
  $exe=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
  $pi=[Diagnostics.ProcessStartInfo]::new($exe,$args);$pi.UseShellExecute=$false;$pi.CreateNoWindow=$true
  $script:autoCpuRun=$dir;$script:owlSeen=0;$script:nightOptSent=0;$script:nightOptStopRequested=$false
  $script:autoCpuProc=[Diagnostics.Process]::Start($pi)
  Send-Owl @{nightOptState='starting'};$script:nightOptState='starting'
 }catch{Publish-NightOpt 'failed'}
}
function Request-NightOptStop{
 if(!$script:autoCpuProc -or !$script:autoCpuRun -or $script:autoCpuProc.HasExited){return}
 [IO.File]::WriteAllText((Join-Path $script:autoCpuRun 'stop'),'')
 $script:nightOptStopRequested=$true
}
function Stop-NightOpt{
 if(!$script:autoCpuProc -or !$script:autoCpuRun -or $script:autoCpuProc.HasExited){Publish-NightOpt 'off';return}
 try{Request-NightOptStop;Publish-NightOpt 'stopping'}catch{Publish-NightOpt 'failed'}
}
function Update-NightOpt{
 if(!$script:autoCpuProc -or !$script:autoCpuRun){return}
 $ev=Join-Path $script:autoCpuRun 'events.jsonl'
 if([IO.File]::Exists($ev)){
  try{
   $lines=@(Get-Content -LiteralPath $ev -Encoding UTF8 -TotalCount ($script:nightOptSent+200))
   for($j=$script:nightOptSent;$j -lt $lines.Count;$j++){
    try{$event=$lines[$j]|ConvertFrom-Json -ErrorAction Stop}catch{break}
    $script:nightOptSent++
    if($event.state -in 'running','waiting' -and $script:nightOptState -eq 'starting' -and !$script:nightOptStopRequested){Publish-NightOpt 'on';Sync-SbGroupMode}
    if($event.state -in 'applied','restored'){Send-Owl @{autoObserve=@{state=$event.state;ts=$event.ts;app=$event.app;reason=$event.reason;mode=$event.mode;seconds=$event.seconds;count=$event.count;keys=@($event.keys)}}}
    if($event.state -like 'skipped-*'){Send-Owl @{yieldResult=@{state=$event.state;reason=$event.reason;app=$event.app;ts=$event.ts}}}
    if($event.state -eq 'failed'){Publish-NightOpt 'failed'}
   }
  }catch{}
 }
 if($script:autoCpuProc.HasExited){
  Sync-OwlActions
  if($script:nightOptState -ne 'failed'){if($script:nightOptStopRequested -and $script:autoCpuProc.ExitCode -eq 0){Publish-NightOpt 'off'}else{Publish-NightOpt 'failed'}}
  $script:autoCpuProc.Dispose();$script:autoCpuProc=$null
 }
}