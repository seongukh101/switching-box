$script:pcInfoJob=$null;$script:pcInfoWorker=$null;$script:pcInfoCache=$null;$script:pcInfoAt=[datetime]::MinValue
function Request-SbPcInfo([bool]$Refresh){
 $age=([datetime]::UtcNow-$script:pcInfoAt).TotalSeconds
 if($script:pcInfoCache -and (($Refresh -and $age -lt 10) -or (!$Refresh -and $age -lt 180))){Send-Owl @{pcSummary=$script:pcInfoCache};return}
 if($script:pcInfoJob){return}
 try{
  $script:pcInfoWorker=[PowerShell]::Create()
  $p=Join-Path $PSScriptRoot 'Read-NightPcSummary.ps1'
  [void]$script:pcInfoWorker.AddScript([IO.File]::ReadAllText($p))
  $script:pcInfoJob=$script:pcInfoWorker.BeginInvoke()
 }catch{
  if($script:pcInfoWorker){$script:pcInfoWorker.Dispose();$script:pcInfoWorker=$null}
  Send-Owl @{pcSummary=@{state='unavailable'}}
 }
}
function Complete-SbPcInfo {
 if(!$script:pcInfoJob -or !$script:pcInfoJob.IsCompleted){return}
 $data=@{state='unavailable'}
 try{
  $out=@($script:pcInfoWorker.EndInvoke($script:pcInfoJob))
  if($out.Count -eq 1){$candidate=([string]$out[0])|ConvertFrom-Json;if($candidate.state -eq 'ok'){$data=$candidate}}
 }catch{}
 finally{$script:pcInfoWorker.Dispose();$script:pcInfoWorker=$null;$script:pcInfoJob=$null}
 $script:pcInfoCache=$data;$script:pcInfoAt=[datetime]::UtcNow
 Send-Owl @{pcSummary=$data}
}
