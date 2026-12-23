# 피크 해석에 쓰는 앱별 사용량을 읽고, 사용자가 누른 요청을 엔진에 전달한다. 이름과 수치만 다루며 앱을 닫거나 메모리를 비우지 않는다.
$script:sbPeakNext=[datetime]::MinValue;$script:sbPeakReady=$false;$script:sbGroupMode=$false
try{Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'SbPeak.cs'),[Text.Encoding]::UTF8)) -ErrorAction Stop;$script:sbPeakReady=$true}catch{}
function Update-SbPeaks{
 if(!$script:sbPeakReady -or !$script:collecting -or [datetime]::UtcNow -lt $script:sbPeakNext){return}
 $script:sbPeakNext=[datetime]::UtcNow.AddSeconds(2.5)
 try{$view.CoreWebView2.PostWebMessageAsJson('{"peakApps":'+[SbPeak]::Read($PID)+'}')}catch{}
}
function Test-SbAppKey($Key){$Key -is [string] -and $Key -match '^\d{1,9}:\d{1,19}$' -and (($script:sbPeakReady -and [SbPeak]::Known($Key)) -or $script:rowIconAllowed.ContainsKey($Key))}
function Write-SbEngineFile([string]$Name,[string]$Text=''){
 if(!$script:autoCpuProc -or !$script:autoCpuRun -or $script:autoCpuProc.HasExited -or $script:nightOptStopRequested){return $false}
 $file=Join-Path $script:autoCpuRun $Name
 try{[IO.File]::WriteAllText($file+'.tmp',$Text);[IO.File]::Copy($file+'.tmp',$file,$true);[IO.File]::Delete($file+'.tmp');$true}catch{$false}
}
function Request-SbYield($Key){
 if(!(Test-SbAppKey $Key)){Send-Owl @{yieldResult=@{state='skipped-user';reason='target-not-found'}};return}
 if(!(Write-SbEngineFile 'yield' $Key)){Send-Owl @{yieldResult=@{state='skipped-user';reason='engine-off'}}}
}
function Stop-SbYield{[void](Write-SbEngineFile 'yield-cancel')}
function Set-SbGroupMode([bool]$Enabled){$script:sbGroupMode=$Enabled;Sync-SbGroupMode}
function Sync-SbGroupMode{
 if($script:sbGroupMode){[void](Write-SbEngineFile 'group-on')}
 elseif($script:autoCpuRun){try{[IO.File]::Delete((Join-Path $script:autoCpuRun 'group-on'))}catch{}}
}
function Show-SbApp($Key){
 $ok=$false
 if($script:sbPeakReady -and (Test-SbAppKey $Key)){try{$ok=[SbPeak]::ShowApp($Key)}catch{}}
 if(!$ok){Send-Owl @{showAppFailed=$true}}
}
function Open-SbStartupApps{try{$si=[Diagnostics.ProcessStartInfo]::new('ms-settings:startupapps');$si.UseShellExecute=$true;[void][Diagnostics.Process]::Start($si)}catch{}}
function Add-SbPeakRecord($m){
 $now=[datetimeoffset]::UtcNow.ToUnixTimeMilliseconds()
 if($m.kind -notin 'cpu','ram' -or $m.text -isnot [string] -or !$m.text -or !($m.ts -is [long] -or $m.ts -is [int]) -or $m.ts -gt $now -or $m.ts -lt $now-600000){return}
 $text=$m.text -replace '[\x00-\x1f]',' ';$app=if($m.app -is [string]){$m.app -replace '[\x00-\x1f]',' '}else{''}
 Add-OwlRow $m.kind $text.Substring(0,[Math]::Min(270,$text.Length)) ([long]$m.ts) @{app=$app.Substring(0,[Math]::Min(80,$app.Length));reason='peak-insight'}
}
