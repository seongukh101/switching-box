[CmdletBinding()]
param([switch]$Smoke,[switch]$Live,[string]$LiveLog,[switch]$Thermal,[switch]$ThermalVerify,[switch]$MotionSmoke,[switch]$CpuPilotSmoke,[switch]$AutoLaunchSmoke,[switch]$ControlsSmoke,[switch]$QuietStartup,[switch]$ClockCompare,[switch]$NightPreview,[switch]$NightPreviewVerify,[switch]$NightObserve,[switch]$NightObserveVerify,[switch]$NightObserveStartup)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Language.ps1')
if($NightObserveVerify){$NightObserve=$true}
if($MotionSmoke){
 if($NightObserve -or $NightObserveVerify -or $NightObserveStartup -or $Live -or $Thermal -or $Smoke -or $CpuPilotSmoke -or $AutoLaunchSmoke -or $ControlsSmoke -or $QuietStartup -or $ClockCompare -or $NightPreview -or $NightPreviewVerify -or $ThermalVerify -or $LiveLog){throw 'Motion check only accepts synthetic input.'}
}else{
 if(!$NightObserve -or $Live -or $Smoke -or $Thermal -or $ThermalVerify -or $CpuPilotSmoke -or $AutoLaunchSmoke -or $ControlsSmoke -or $QuietStartup -or $ClockCompare -or $NightPreview -or $NightPreviewVerify -or $LiveLog){throw 'This build permits the approved night mode only.'}
 $Live=$true
}
if($NightObserveStartup){$QuietStartup=$true}
$qaSuffix=if($NightObserveVerify -or $MotionSmoke){'.QA'}else{''}
[bool]$observeFirst=$false
$script:observeInstance=[Threading.Mutex]::new($true,('Local\SwitchingBox.NightOptimization.v20'+$qaSuffix),[ref]$observeFirst)
$script:observeShowName='Local\SwitchingBox.ShowDashboard.NightOptimization.v25'+$qaSuffix
if(!$observeFirst){
 if(!$NightObserveStartup){
  $shown=$false
  for($retry=0;$retry -lt 12;$retry++){
   try{$other=[Threading.EventWaitHandle]::OpenExisting($script:observeShowName);[void]$other.Set();$other.Dispose();$shown=$true;break}
   catch [Threading.WaitHandleCannotBeOpenedException]{Start-Sleep -Milliseconds 100}
  }
  if(!$shown -and !$NightObserveVerify -and !$MotionSmoke){Add-Type -AssemblyName System.Windows.Forms;[void][Windows.Forms.MessageBox]::Show((SbText '이전 스위칭 박스를 완전히 종료한 뒤 켜 주세요.'),'Switching Box v25')}
 }
 $script:observeInstance.Dispose()
 exit
}
if($NightPreviewVerify){$NightPreview=$true}
if($NightPreview -and ($Live -or $Thermal -or $ThermalVerify -or $Smoke -or $MotionSmoke -or $CpuPilotSmoke -or $ControlsSmoke -or $AutoLaunchSmoke -or $QuietStartup -or $ClockCompare)){throw 'Night Preview excludes all live and system-control modes.'}
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
# 고배율 화면에서 창이 흐리게 늘어나지 않도록, 창을 만들기 전에 이 프로세스만 실제 해상도를 쓴다. Windows 설정은 바꾸지 않는다.
$script:uiScale=1.0
try{
 Add-Type -Namespace SbUi -Name Dpi -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();' -ErrorAction Stop
 [void][SbUi.Dpi]::SetProcessDPIAware()
 $dc=[Drawing.Graphics]::FromHwnd([IntPtr]::Zero);try{$script:uiScale=[Math]::Max(1.0,[Math]::Min(4.0,$dc.DpiX/96.0))}finally{$dc.Dispose()}
}catch{}
$sdk=Join-Path $PSScriptRoot 'WebView2'
try{
 if(!$([Environment]::Is64BitProcess)){throw 'x64 PowerShell required'}
 foreach($dll in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','runtimes\win-x64\native\WebView2Loader.dll'){
  $f=Join-Path $sdk $dll
  if(!(Test-Path -LiteralPath $f -PathType Leaf)){throw 'WebView2 SDK files missing'}
  if($dll -notlike 'runtimes*'){Add-Type -Path $f}
 }
 if(![Microsoft.Web.WebView2.Core.CoreWebView2Environment]::GetAvailableBrowserVersionString()){throw 'WebView2 Runtime missing'}
}catch{
 if($Live -and !$QuietStartup){
  [void][Windows.Forms.MessageBox]::Show((SbText 'Microsoft Edge WebView2 Runtime을 확인해 주세요. 회사 PC에서는 IT 담당자에게 설치를 요청해 주세요.'),(SbText '스위칭 박스'))
 }
 throw
}
$form=[Windows.Forms.Form]::new()
$form.Icon=[Drawing.Icon]::new((Join-Path $PSScriptRoot 'Owl.ico'))
$form.Text=(SbText 'Switching Box | 야간 관제실 · CPU 최적화')
if($NightPreview){$form.Text=(SbText 'Switching Box | 야간 관제실 · 가상 데이터')}
$form.StartPosition='CenterScreen'
$area=[Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$form.Size=[Drawing.Size]::new([Math]::Min([int](1280*$script:uiScale),$area.Width),[Math]::Min([int](940*$script:uiScale),$area.Height))
$form.MinimumSize=[Drawing.Size]::new([int](580*$script:uiScale),[int](540*$script:uiScale))
$form.BackColor=[Drawing.Color]::FromArgb(18,14,22)
$view=[Microsoft.Web.WebView2.WinForms.WebView2]::new()
$view.Dock='Fill'
$view.CreationProperties=[Microsoft.Web.WebView2.WinForms.CoreWebView2CreationProperties]::new()
$view.CreationProperties.UserDataFolder=Join-Path $env:LOCALAPPDATA ('SwitchingBox.NightOptimization.v25\Profile'+$qaSuffix)
$form.Controls.Add($view)
$script:showOwlEvent=$null
if(($Live -or ($ControlsSmoke -and $QuietStartup)) -and !$ThermalVerify -and !$ClockCompare){
 $script:showOwlEvent=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::AutoReset,$script:observeShowName)
 if($QuietStartup){$form.ShowInTaskbar=$false;$form.Opacity=0}
 $form.Add_FormClosed({if($NightObserve){try{Request-NightOptStop;if($script:autoCpuProc){[void]$script:autoCpuProc.WaitForExit(3500)}}catch{}};if($script:showOwlEvent){$script:showOwlEvent.Dispose()};if($script:observeInstance){$script:observeInstance.Dispose()}})
}
. (Join-Path $PSScriptRoot 'OwlControls.ps1')
. (Join-Path $PSScriptRoot 'NightStartup.ps1')
. (Join-Path $PSScriptRoot 'NightPcSummaryHost.ps1')
. (Join-Path $PSScriptRoot 'NightProcessIconHost.ps1')
. (Join-Path $PSScriptRoot 'NightOptimizationHost.ps1')
. (Join-Path $PSScriptRoot 'Report7.ps1')
. (Join-Path $PSScriptRoot 'ProcessOverview.ps1')
. (Join-Path $PSScriptRoot 'PeakHost.ps1')
Initialize-OwlControls

$script:secProcess=$null
$script:secAt=[datetime]::MinValue
$script:secLast=$null
$script:secDemo='match'
function Send-SbSecurity($data){Send-Owl @{security=$data}}
function Read-SbSecurity {
 if(!$script:secProcess){return}
 if($script:secProcess.HasExited){
  $payload=$null
  try{if($script:secProcess.ExitCode -eq 0){$payload=$script:secOutput.GetAwaiter().GetResult()|ConvertFrom-Json}}catch{}
  $script:secProcess.Dispose();$script:secProcess=$null
  if(!$payload){$payload=@{newsState='unavailable';windowsState='unavailable'}}
  $script:secLast=$payload;Send-SbSecurity $payload
 }elseif(([datetime]::UtcNow-$script:secAt).TotalSeconds -gt 25){
  try{$script:secProcess.Kill()}catch{}
  $script:secProcess.Dispose();$script:secProcess=$null
  $script:secLast=@{newsState='unavailable';windowsState='unavailable'};Send-SbSecurity $script:secLast
 }
}
function Start-SbSecurity {
 if($ControlsSmoke){

  $demo=@{id='CVE-2026-12345';title='Windows 검수용 공지';date='2026-12-14T12:00:00Z'}
  switch($script:secDemo){
   'match' {$script:secDemo='offline';Send-SbSecurity @{news=@($demo);newsState='online';newsChecked='2026-12-15T03:00:00Z';windows=@(@{kb='KB1234567';title='가상 보안 업데이트'});windowsState='local';build='26100.1234';restart=$false}}
   'offline' {$script:secDemo='zero';Send-SbSecurity @{news=@($demo);newsState='cached-offline';newsChecked='2026-12-15T03:00:00Z';windows=@();windowsState='unavailable'}}
   default {Send-SbSecurity @{news=@();newsState='unavailable';windows=@();windowsState='local';restart=$false}}
  }
  return
 }

 if($script:secProcess){return}
 if($script:secLast -and ([datetime]::UtcNow-$script:secAt).TotalSeconds -lt 45){Send-SbSecurity $script:secLast;return}
 $script:secAt=[datetime]::UtcNow
 try{
  $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
  $file=Join-Path $PSScriptRoot 'Read-SecurityStatus.ps1'
  $pi=[Diagnostics.ProcessStartInfo]::new($exe)
  $pi.Arguments=('-NoProfile -NonInteractive -Mta -File "{0}"' -f $file)
  $pi.CreateNoWindow=$true;$pi.UseShellExecute=$false;$pi.RedirectStandardOutput=$true
  $pi.StandardOutputEncoding=[Text.UTF8Encoding]::new($false)
  $script:secProcess=[Diagnostics.Process]::Start($pi)
  $script:secOutput=$script:secProcess.StandardOutput.ReadToEndAsync()
 }catch{
  if($script:secProcess){try{$script:secProcess.Kill()}catch{};$script:secProcess.Dispose();$script:secProcess=$null}
  Send-SbSecurity @{newsState='unavailable';windowsState='unavailable'}
 }
}
function Open-SbSecurityLink([string]$cmd,[string]$id){
 if(!$Live -or $ControlsSmoke -or $AutoLaunchSmoke -or $ThermalVerify){return}
 $uri=if($cmd -eq 'security-settings'){'ms-settings:windowsupdate'}elseif($cmd -eq 'security-news' -and $id -cmatch '^CVE-\d{4}-\d{4,12}$'){'https://msrc.microsoft.com/update-guide/vulnerability/'+ $id}
 if($uri){$si=[Diagnostics.ProcessStartInfo]::new($uri);$si.UseShellExecute=$true;try{[void][Diagnostics.Process]::Start($si)}catch{}}
}

$script:liveCpuNextSync=[DateTime]::MinValue;$timer=[Windows.Forms.Timer]::new();$timer.Interval=150
$script:result='Not completed';$script:stage='boot'
$script:until=[DateTime]::UtcNow.AddSeconds(38)
if(($Smoke -or $MotionSmoke) -and ($Live -or $Thermal)){throw 'Smoke and Live are separate modes.'}
$script:previewUrl='https://switching-box-preview.invalid/'+$(if($script:sbLocale -eq 'en'){'Dashboard.en.html'}else{'Dashboard.html'})
if($Live -or $CpuPilotSmoke -or $AutoLaunchSmoke -or $ControlsSmoke){$script:previewUrl+='?live=1'}; if($CpuPilotSmoke -or $ClockCompare){$script:previewUrl+='&noAuto=1'};if($ControlsSmoke){$script:previewUrl+='&noAuto=1&controls=1'}
if($NightObserve){$script:previewUrl+='&noAuto=1&observeOnly=1&optimizeAuto=1'}
$script:previewUrl+= $(if($script:previewUrl.Contains('?')){'&'}else{'?'})+'langPref='+$script:sbPreference

$script:collectJob=$null
$script:lastRead=[datetime]::MinValue
$script:reader=$null
$script:worker=$null
$script:collecting=$false
$script:collectorScript=$null
$script:token=0
$script:collectorText=@'
param([int]$token)
function getrow($name,$f){try{Get-CimInstance -ClassName $name -Filter $f -OperationTimeoutSec 3 -ErrorAction Stop | Select-Object -First 1}catch{$null}}
function bounded($v,[double]$lo,[double]$hi){if($null -eq $v){return $null};$x=[double]$v;if([double]::IsNaN($x)-or [double]::IsInfinity($x)-or $x -lt $lo -or $x -gt $hi){return $null};$x}
$cpu=getrow 'Win32_PerfFormattedData_PerfOS_Processor' "Name='_Total'"
if(!$script:hwRead){
 $script:hwRead=$true
 $chip=getrow 'Win32_Processor' $null
 if($chip.Name){$script:model=([string]$chip.Name -replace '\s+',' ').Trim()}
 try{
  $modules=@(Get-CimInstance -ClassName Win32_PhysicalMemory -OperationTimeoutSec 3 -ErrorAction Stop)
  if($modules.Count -gt 0 -and @($modules|Where-Object {!$_.Capacity}).Count -eq 0){$script:installed=($modules|Measure-Object -Property Capacity -Sum).Sum}
 }catch{}
 try{
  $ld=getrow 'Win32_LogicalDisk' ("DeviceID='"+$env:SystemDrive+"'")
  if($ld){
   $parts=@(Get-CimAssociatedInstance -InputObject $ld -Association Win32_LogicalDiskToPartition -OperationTimeoutSec 3 -ErrorAction Stop)
   if($parts.Count -eq 1){
    $devices=@(Get-CimAssociatedInstance -InputObject $parts[0] -Association Win32_DiskDriveToDiskPartition -OperationTimeoutSec 3 -ErrorAction Stop)
    if($devices.Count -eq 1 -and $devices[0].Size -gt 0){$script:systemDisk=[double]$devices[0].Size}
   }
  }
 }catch{}
}
$mem=getrow 'Win32_PerfFormattedData_PerfOS_Memory' $null
$disk=getrow 'Win32_PerfFormattedData_PerfDisk_LogicalDisk' ("Name='"+$env:SystemDrive+"'")
if($null -eq $script:sbTotal){$os=getrow 'Win32_OperatingSystem' $null;if($os -and $os.TotalVisibleMemorySize -gt 0){$script:sbTotal=[double]$os.TotalVisibleMemorySize/1048576}}
$free=if($mem){bounded ($mem.AvailableMBytes/1024.0) 0 100000}else{$null}
$ram=if($null -ne $free -and $script:sbTotal -gt 0 -and $free -le $script:sbTotal){100*(1-$free/$script:sbTotal)}else{$null}
$idle=if($disk){bounded $disk.PercentIdleTime 0 100}else{$null}
$commit=if($mem -and $mem.CommitLimit -gt 0){bounded (100.0*$mem.CommittedBytes/$mem.CommitLimit) 0 100}else{$null}
[pscustomobject]@{token=$token;ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();cpu=if($cpu){bounded $cpu.PercentProcessorTime 0 100}else{$null};ram=$ram;free=$free;total=$script:sbTotal;ssd=if($null -ne $idle){100-$idle}else{$null};commit=$commit;drive=$env:SystemDrive;temp=$null;clockMHz=$null;cpuModel=$script:model;installedRam=$script:installed;systemDisk=$script:systemDisk}|ConvertTo-Json -Compress
'@
if($Live){
 $script:worker=[runspacefactory]::CreateRunspace();$script:worker.Open()
 $script:reader=[powershell]::Create()
 $script:reader.Runspace=$script:worker
}


$script:thPipe=$null;$script:thConn=$null;$script:thReader=$null;$script:thRead=$null;$script:thLatest=$null;$script:thProcess=$null
$script:lastLiveState=[datetime]::MinValue;$script:thStatus='disabled';$script:thUntil=[datetime]::MinValue;$script:thValid=0
function Stop-SbThermal {
 if($script:thPipe){try{$script:thPipe.Dispose()}catch{}}
 if($script:thReader){try{$script:thReader.Dispose()}catch{}}
 $script:thPipe=$null;$script:thConn=$null;$script:thReader=$null;$script:thRead=$null;$script:thLatest=$null
}
$script:sbSensorAttempted=$false
$script:sbPawnInstaller=$null
$script:sbSensorReg=$null
$script:sbWasVisible=$false
function Test-SbPawnDriver{
 try{
  $k=Get-Item -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services' -ErrorAction Stop
  return ($k.GetSubKeyNames() -contains 'PawnIO')
 }catch{return $null}
}
function Get-SbSensorPath([string]$prefix){
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 Join-Path ([Environment]::GetFolderPath('ProgramFiles')) ($prefix+$sid)
}
function Find-SbSensorPath{
 foreach($prefix in 'SwitchingBox.FullPilotSensor.v25-','SwitchingBox.FullPilotSensor.v18-','SwitchingBox.FullPilotSensor.v17-','SwitchingBox.FullPilotSensor.v16-','SwitchingBox.FullPilotSensor.v15-','SwitchingBox.FullPilotSensor.v14-','SwitchingBox.FullPilotSensor.v13-','SwitchingBox.FullPilotSensor.v12-','SwitchingBox.FullPilotSensor.v11-','SwitchingBox.FullPilotSensor.v10-','SwitchingBox.FullPilotSensor.v9-','SwitchingBox.FullPilotSensor.v8-','SwitchingBox.FullPilotSensor.v7-','SwitchingBox.FullPilotSensor.v6-','SwitchingBox.FullPilotSensor.v5-','SwitchingBox.FullPilotSensor.v3-','SwitchingBox.FullPilotSensor.v2-','SwitchingBox.GuiPilotSensor.v1-','SwitchingBox.FullPilotSensor.v10-','SwitchingBox.FullPilotSensor.v9-','SwitchingBox.FullPilotSensor.v8-','SwitchingBox.FullPilotSensor.v7-','SwitchingBox.FullPilotSensor.v6-','SwitchingBox.FullPilotSensor.v5-','SwitchingBox.FullPilotSensor.v3-','SwitchingBox.FullPilotSensor.v2-','SwitchingBox.GuiPilotSensor.v1-','SwitchingBox.PilotSensor.v1-','SwitchingBox.SensorStartup.v1-'){
  $dir=Get-SbSensorPath $prefix
  if([IO.File]::Exists((Join-Path $dir 'TaskAcl-v2.ok'))){return $dir}
 }
}
function Send-SbSensorSetup([string]$message=''){
 if(!$Live -and !$ControlsSmoke){return}
 $driver=Test-SbPawnDriver
 $state=if($ControlsSmoke -or $driver -eq $false){'missing'}elseif($driver -eq $true){'present'}else{'unknown'}
 Send-Owl @{sensorSetup=@{state=$state;message=$message;test=[bool]$ControlsSmoke}}
}
function Start-SbSensorLink{
 if($NightObserve -or !$Live -or $ControlsSmoke -or $ThermalVerify -or $ClockCompare -or !$form.Visible -or $script:sbSensorAttempted -or $script:sbPawnInstaller -or $script:sbSensorReg){return}
 if((Test-SbPawnDriver) -ne $true -or (Read-SbStartupSensor)){return}
 $script:sbSensorAttempted=$true
 try{
  $ps=Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
  $file=Join-Path $PSScriptRoot 'SensorSetup\Set-SensorStartup.ps1'
  $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
  # Only the sensor component requests elevation. The optimizer and UI remain unprivileged.
  $script:sbSensorReg=Start-Process -FilePath $ps -Verb RunAs -ArgumentList ('-NoProfile -NonInteractive -File "'+$file+'" -Mode Enable -ExpectedSid '+$sid) -WindowStyle Hidden -PassThru
  Send-SbSensorSetup '센서를 연결하는 중이에요. 자동 최적화는 그대로 동작해요.'
 }catch{Send-SbSensorSetup '센서 연결에 관리자 승인이 필요해요. 자동 최적화는 계속 동작해요.'}
}
function Open-SbPawnIo{
 if($ControlsSmoke){Send-Owl @{sensorSetupOpened=$true};return}
 if(!$Live -or $ThermalVerify -or $ClockCompare -or $script:sbPawnInstaller){return}
 if((Test-SbPawnDriver) -ne $false){Send-SbSensorSetup;return}
 $page='https://pawnio.eu/'
 $p=Join-Path $PSScriptRoot 'SensorSetup\PawnIO_setup.exe'
 try{
  $sig=Get-AuthenticodeSignature -LiteralPath $p -ErrorAction Stop
  if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '(^|, )CN=namazso\.eu(,|$)' -or (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ne '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'){throw 'Verification failed'}
 }catch{
  Send-SbSensorSetup '동봉 설치 파일을 확인할 수 없어요. PawnIO 공식 사이트에서 서명된 버전을 설치해 주세요: https://pawnio.eu/'
  return
 }
 try{
  $go=[Windows.Forms.MessageBox]::Show($form,(SbText 'CPU 온도와 클럭 측정에 필요한 공식 PawnIO를 설치할까요? 설치 창에서 서명된 공식 버전을 사용해 주세요. 설치하지 않아도 최적화는 계속돼요.'),(SbText 'CPU 온도·클럭 측정'),[Windows.Forms.MessageBoxButtons]::YesNo,[Windows.Forms.MessageBoxIcon]::Question)
  if($go -ne 'Yes'){return}
  $pi=[Diagnostics.ProcessStartInfo]::new($p);$pi.UseShellExecute=$true
  $script:sbPawnInstaller=[Diagnostics.Process]::Start($pi)
 }catch{Send-SbSensorSetup '설치가 취소됐거나 차단됐어요. 회사 PC라면 IT 담당자에게 문의해 주세요.'}
}
function Update-SbSensorLink{
 if($NightObserve -or !$Live -or $ClockCompare -or $ThermalVerify){return}
 if($script:sbPawnInstaller -and $script:sbPawnInstaller.HasExited){
  $script:sbPawnInstaller.Dispose();$script:sbPawnInstaller=$null
  if((Test-SbPawnDriver) -eq $true){Send-SbSensorSetup;Start-SbSensorLink}
  else{Send-SbSensorSetup '드라이버 설치가 아직 확인되지 않았어요. 설치가 재시작을 요구했다면 먼저 작업을 저장해 주세요.'}
 }
 if($script:sbSensorReg -and $script:sbSensorReg.HasExited){
  $ok=$script:sbSensorReg.ExitCode -eq 0 -and (Find-SbSensorPath)
  $script:sbSensorReg.Dispose();$script:sbSensorReg=$null
  if($ok){Send-SbSensorSetup}
  else{Send-SbSensorSetup '센서를 연결하지 못했어요. 회사 정책으로 제한된 경우 IT 담당자에게 문의해 주세요.'}
 }
 if($form.Visible -and !$script:sbWasVisible){Start-SbSensorLink}
 $script:sbWasVisible=$form.Visible
}
function Read-SbStartupSensor{
 try{
  $base=Find-SbSensorPath;if(!$base){return $null}
  $path=Join-Path $base 'Sensor.json'
  $f=[IO.FileInfo]::new($path)
  if(!$f.Exists -or $f.Length -gt 4096){return $null}
  $reading=[IO.File]::ReadAllText($path)|ConvertFrom-Json
  if($reading.kind -ne 'CPU Package' -or $reading.ts -isnot [ValueType]){return $null}
  $age=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()-[long]$reading.ts
  if($age -lt -500 -or $age -gt 5000){return $null}
  if($null -ne $reading.temp -and ($reading.temp -isnot [ValueType] -or $reading.temp -le 0 -or $reading.temp -gt 125)){$reading.temp=$null}
  if($reading.clockMHz -isnot [ValueType] -or $reading.clockMHz -lt 100 -or $reading.clockMHz -gt 10000 -or $reading.clockCount -lt 1){$reading.clockMHz=$null}
  return $reading
 }catch{return $null}
}
function Read-SbThermal {
 if(!$script:thPipe){return}
 try{
  if(!$script:thReader){
   if(!$script:thConn.IsCompleted){if([datetime]::UtcNow -gt $script:thUntil){$script:thStatus='unavailable';Stop-SbThermal};return}
   $script:thConn.GetAwaiter().GetResult()
   $script:thReader=[IO.StreamReader]::new($script:thPipe,[Text.UTF8Encoding]::new($false))
   $script:thRead=$script:thReader.ReadLineAsync()
  }
  if($script:thRead.IsCompleted){
   $line=$script:thRead.GetAwaiter().GetResult()
   if(!$line){$script:thStatus='unavailable';Stop-SbThermal;return}
   $reading=$line|ConvertFrom-Json
   if($reading.kind -eq 'CPU Package' -and $reading.ts -is [ValueType]){
    $script:thLatest=$reading
    if($null -ne $reading.temp -and $reading.temp -gt 0 -and $reading.temp -le 125){$script:thStatus='ready';$script:thValid++}else{$script:thStatus='unavailable'}
   }else{$script:thLatest=$null;$script:thStatus='unavailable'}
   $script:thRead=$script:thReader.ReadLineAsync()
  }
 }catch{$script:thStatus='unavailable';Stop-SbThermal}
}

if($MotionSmoke){$script:motionSource=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Motion-QA.js'))}
if($script:showOwlEvent){
 $script:restoreOwlTimer=[Windows.Forms.Timer]::new()
 $script:restoreOwlTimer.Interval=250
 $script:restoreOwlTimer.Add_Tick({if($script:showOwlEvent.WaitOne(0)){Show-OwlWindow}})
 $script:restoreOwlTimer.Start()
 $form.Add_FormClosing({if(!$_.Cancel -and $script:owlQuit){$script:restoreOwlTimer.Stop()}})
 $form.Add_FormClosed({$script:restoreOwlTimer.Stop();$script:restoreOwlTimer.Dispose()})
}
$form.Add_Shown({
 try{$script:job=$view.EnsureCoreWebView2Async();if($QuietStartup -and ($Live -or $ControlsSmoke)){Hide-OwlWindow};$timer.Start()}
 catch{$script:result=$_.Exception.GetBaseException().Message;$form.Close()}
})
$script:cpuPilot=$null
$script:cpuPilotDir=$null
function Send-CpuPilot($state,$data=$null){
 $view.CoreWebView2.PostWebMessageAsJson((@{cpuPilot=$state;data=$data}|ConvertTo-Json -Compress -Depth 8))
}
function Start-CpuPilot {
 if($script:cpuPilot){return}
 $bench=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\SwitchingBox.AutoOptimize.Isolated\Compare-ProBalance.ps1'))
 if(!(Test-Path -LiteralPath $bench -PathType Leaf)){Send-CpuPilot 'failed';return}
 $script:cpuPilotDir=Join-Path ([IO.Path]::GetTempPath()) ('SbDashboardCpu-'+[Guid]::NewGuid().ToString('N'))
 [void][IO.Directory]::CreateDirectory($script:cpuPilotDir)
 $out=Join-Path $script:cpuPilotDir 'result.json'
 $err=Join-Path $script:cpuPilotDir 'error.txt'
 $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
 $arg='-NoProfile -NonInteractive -File "'+$bench+'"'
 $script:cpuPilot=Start-Process -FilePath $exe -ArgumentList $arg -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
 Send-CpuPilot 'running'
}
function Send-NightPreviewFrame($core){
 $ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
 $rows=@(
  @{pid=10;birth='10';app='Microsoft Edge WebView2';mem=432013312;priority='BelowNormal';cpuMs=4520},
  @{pid=11;birth='11';app='Adobe Photoshop';mem=4509925376;priority='Normal';cpuMs=7580},
  @{pid=12;birth='12';app='Microsoft Edge';mem=1395654656;priority='Normal';cpuMs=3230},
  @{pid=13;birth='13';app='Microsoft Teams';mem=805306368;priority='Normal';cpuMs=2360}
 )
 $first=@(foreach($r in $rows){@{pid=$r.pid;birth=$r.birth;app=$r.app;mem=$r.mem;priority=$r.priority;cpuMs=2000}})
 $acts=@(@{kind='applied';ts=$ts-1500;detail=@{key='qa:a:10:10'}},@{kind='restored';ts=$ts-6000;detail=@{key='qa:a:13:13';reason='lease-ended'}})
 $core.PostWebMessageAsJson((@{processOverview=@{ts=$ts-3000;front=11;cores=10;rows=$first};processActions=@()}|ConvertTo-Json -Depth 8 -Compress))
 $core.PostWebMessageAsJson((@{processOverview=@{ts=$ts;front=11;cores=10;rows=$rows};processActions=$acts}|ConvertTo-Json -Depth 8 -Compress))
 [void]$core.ExecuteScriptAsync('window.sbNightFixtureFeed && window.sbNightFixtureFeed()')
}

$timer.Add_Tick({
 try{
  if($script:stage -ne 'live' -and [DateTime]::UtcNow -gt $script:until){throw ('Timeout: '+$script:stage)}
  if($script:stage -eq 'boot' -and $script:job.IsCompleted){
   if($script:job.IsFaulted){throw $script:job.Exception.GetBaseException()}
   $core=$view.CoreWebView2
   $core.Settings.IsWebMessageEnabled=[bool]($NightPreview -or $Live -or $CpuPilotSmoke -or $AutoLaunchSmoke -or $ControlsSmoke)
   $core.Settings.AreHostObjectsAllowed=$false
   $core.Settings.AreDevToolsEnabled=$false
   $core.Settings.AreDefaultContextMenusEnabled=$false
   $core.Add_NewWindowRequested({param($sender,$e) $e.Handled=$true})
   $core.Add_NavigationStarting({param($sender,$e) if($e.Uri -notin @('about:blank',$script:previewUrl)){$e.Cancel=$true}})

   if($Live -or $CpuPilotSmoke -or $AutoLaunchSmoke -or $ControlsSmoke){
    $core.Add_WebMessageReceived({
      param($sender,$e)
      if(([uri]$e.Source).Scheme -ne 'https' -or ([uri]$e.Source).Host -ne 'switching-box-preview.invalid'){return}
      try{$m=$e.TryGetWebMessageAsString()|ConvertFrom-Json
       if($NightObserve){
        if($m.cmd -eq 'language-change' -and $m.language -in @('auto','ko','en')){$ok=Set-SbLanguage $m.language;Send-Owl @{languageSetting=@{ok=$ok;preference=$script:sbPreference}};return}
        if($m.cmd -eq 'startup-status'){Send-NightStartupOption;return}
        if($m.cmd -eq 'startup-change' -and $m.enabled -is [bool]){Send-NightStartupOption $m.enabled;return}
        if($m.cmd -eq 'pc-summary'){Request-SbPcInfo ($m.refresh -eq $true);return}
        if($m.cmd -eq 'process-icons'){Request-SbRowIcons $m.ids;return}
        if($m.cmd -eq 'night-opt-start'){Start-NightOpt;return}
        if($m.cmd -eq 'night-opt-stop'){Stop-NightOpt;return}
        if($m.cmd -eq 'yield-start'){Request-SbYield $m.key;return}
        if($m.cmd -eq 'yield-stop'){Stop-SbYield;return}
        if($m.cmd -eq 'group-mode' -and $m.enabled -is [bool]){Set-SbGroupMode $m.enabled;return}
        if($m.cmd -eq 'show-app'){Show-SbApp $m.key;return}
        if($m.cmd -eq 'startup-apps'){Open-SbStartupApps;return}
        if($m.cmd -eq 'peak-record'){Add-SbPeakRecord $m;return}
        if($m.cmd -eq 'report-history'){Sync-OwlActions;Send-Owl @{report7=(Get-SbReportData)};return}
        if($m.cmd -notin 'start','stop'){return}
       }
       if($m.cmd -eq 'security-check' -and (($Live -and !$ThermalVerify -and !$ClockCompare) -or $ControlsSmoke)){Start-SbSecurity;return}
       if($m.cmd -in 'security-settings','security-news'){Open-SbSecurityLink $m.cmd $m.id;return}
       if($m.cmd -eq 'report-history' -and $Live -and !$ControlsSmoke){
        Sync-OwlActions
        Send-Owl @{report7=(Get-SbReportData)}
        return
       }
       if($m.cmd -in 'report-file','report-ports','report-trend' -and $Live -and !$ControlsSmoke){Start-SbReportDiagnostic $m.cmd;return}
       if($m.cmd -eq 'history' -and ($Live -or $ControlsSmoke)){Send-OwlHistory;return}
       if($m.cmd -eq 'sensor-status'){Send-SbSensorSetup;Start-SbSensorLink;return}
       if($m.cmd -eq 'sensor-install'){Open-SbPawnIo;return}
       if($m.cmd -eq 'startup-status' -and ($Live -or $ControlsSmoke)){Send-OwlStartup;return}
       if($m.cmd -eq 'startup-change'){Send-OwlStartup '이 별도 개발판은 Windows 자동 시작을 변경하지 않아요.';return}
       if($m.cmd -eq 'cpu-pilot'){Start-CpuPilot;return}; if(!$Live -and !$AutoLaunchSmoke){return}
       if($m.cmd -eq 'auto-cpu-stop'){
        if($script:autoCpuRun){[IO.File]::WriteAllText((Join-Path $script:autoCpuRun 'stop'),'')}
        return
       }
       if($m.cmd -eq 'live-cpu-trial'){if($ClockCompare){return}
        if($script:autoCpuProc -and !$script:autoCpuProc.HasExited){return}
        $pilot=Join-Path $PSScriptRoot 'AutoCpuObserve.ps1'
        $script:autoCpuRun=Join-Path ([IO.Path]::GetTempPath()) ('SbAutoObserveLiveMHz-'+[Guid]::NewGuid().ToString('N'))
        [void][IO.Directory]::CreateDirectory($script:autoCpuRun)
        $script:owlSeen=0
        $script:autoCpuLast='';$script:liveCpuLastSample=''
        $owner=[Diagnostics.Process]::GetCurrentProcess()
        $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
        $pi=[Diagnostics.ProcessStartInfo]::new($exe)
        $pi.Arguments=('-NoProfile -NonInteractive -Mta -File "{0}" -Owner {1} -OwnerStart {2} -Run "{3}"' -f $pilot,$owner.Id,$owner.StartTime.ToUniversalTime().Ticks,$script:autoCpuRun)
        if($AutoLaunchSmoke){$pi.Arguments+=' -ObserveOnly'};$pi.UseShellExecute=$false;$pi.CreateNoWindow=$true
        $script:autoCpuProc=[Diagnostics.Process]::Start($pi)
        return
       }
       if(($m.cmd -notin 'start','stop') -or $m.token -lt 1 -or $m.token -gt 100000){return}
       $script:token=[int]$m.token
       $script:collecting=$m.cmd -eq 'start';if($NightObserve -and !$script:collecting){Send-Owl @{observationPaused=$true}};if(!$script:collecting){Stop-SbThermal;if($LiveLog){[IO.File]::WriteAllText($LiveLog+'.stopack','stopped')}}
       if($script:collecting){$script:lastRead=[datetime]::MinValue}
      }catch{}
    })
   }

   $core.Add_NavigationCompleted({
    param($sender,$e)
    if(!$e.IsSuccess){$script:result=('Navigation failed: '+$e.WebErrorStatus);$form.Close();return}
    if($NightPreview){
     $script:stage='night-preview';$script:until=[datetime]::UtcNow.AddSeconds(20)
     $script:nightSetup=$sender.ExecuteScriptAsync([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'NightPreviewFixture.js')))
     $script:nightQa=$null;$script:nightLast=[datetime]::MinValue;$script:nightDone=$false
     return
    }
    if($ControlsSmoke){
     $script:stage='controls-smoke'
     if($QuietStartup -and ($form.Visible -or !$script:owlTray -or !$script:owlTray.Visible)){throw 'Login-start tray path did not hide the window.'}
     Hide-OwlWindow
     $script:trayQa=!$form.Visible -and $script:owlTray.Visible
     Show-OwlWindow
     $script:trayQa=$script:trayQa -and $form.Visible -and !$script:owlTray.Visible
     $qa=Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot '..\qa\Controls-QA.js')
     [void]$sender.ExecuteScriptAsync('window.owlQa=null;('+$qa+').then(x=>window.owlQa=x);true')
     $script:controlsJob=$null
     return
    }
    if($AutoLaunchSmoke){$script:stage='auto-smoke';return}
    if($CpuPilotSmoke){
      $script:stage='cpu-smoke';$script:until=[DateTime]::UtcNow.AddSeconds(85)
      [void]$sender.ExecuteScriptAsync('document.querySelector("#cpuPilotRun").click()')
      return
    }
    if($Live){
      $script:stage='live';$script:token=1;$script:collecting=$true
      if($NightObserveVerify){
       $script:observeUntil=[datetime]::UtcNow.AddSeconds(68)
       $script:observeQa=$null
       $js=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\QA\NightObserveVerify.js'))
       [void]$sender.ExecuteScriptAsync('window.sbObserveQa=null;'+$js+'.then(x=>window.sbObserveQa=x).catch(e=>window.sbObserveQa={error:String(e)});true')
      }elseif($NightObserve){Start-NightOpt}
      return
    }; if(!$Smoke -and !$MotionSmoke){$timer.Stop();return}
    if($MotionSmoke){
     $script:stage='motion'
     $script:motionStarted=[datetime]::UtcNow
     $script:motionJob=$sender.ExecuteScriptAsync('window.motionQa=null; ('+$script:motionSource+').then(x=>window.motionQa=x).catch(e=>window.motionQa={error:String(e)});true')
     return
    }
    $script:stage='verify'
    $script:verify=$sender.ExecuteScriptAsync(@'
(() => {
 const q=(s)=>document.querySelector(s), click=(s)=>q(s).click(), checks={};
 checks.portrait=getComputedStyle(q("main"),"::before").backgroundImage.includes("data:image/webp");
 checks.noOverflow=document.documentElement.scrollWidth<=innerWidth+1;
 checks.initialOff=q("#toggle").getAttribute("aria-pressed")==="false";
 click("#toggle");checks.starts=q("#toggle").getAttribute("aria-pressed")==="true";
 click("[data-mode=watch]");checks.watch=q("#dial").textContent.includes("81")&&document.querySelectorAll(".slosh.active").length===3;
 click("#trendPanel summary");lines();checks.lines=q("#trendPanel").open&&document.querySelectorAll("#liveTrends svg").length===3;
 click("#sampleReport summary");checks.report=q("#sampleReport").open;
 click("[data-mode=after]");checks.after=q("#dial").textContent.includes("63")&&document.querySelectorAll(".clock-halo").length===1;
 click("#toggle");checks.stops=q("#toggle").getAttribute("aria-pressed")==="false";
 return checks;
})()
'@)
   })
   $script:stage='load'
   $core.SetVirtualHostNameToFolderMapping('switching-box-preview.invalid',$PSScriptRoot,[Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind]::Deny)
   $core.Navigate($script:previewUrl)
  }

  if($script:stage -eq 'night-preview'){
   if(!$form.Visible -and !$NightPreviewVerify){$script:until=[datetime]::UtcNow.AddSeconds(20);return}
   if(!$script:nightSetup.IsCompleted){return}
   if($script:nightSetup.IsFaulted){throw $script:nightSetup.Exception.GetBaseException()}
   if(($null -eq $script:nightQa) -and ([datetime]::UtcNow-$script:nightLast).TotalSeconds -ge 4){
    Send-NightPreviewFrame $view.CoreWebView2
    $script:nightLast=[datetime]::UtcNow
    if($NightPreviewVerify){
     $js=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\QA\NightNativeVerify.js'))
     [void]$view.CoreWebView2.ExecuteScriptAsync('window.sbNativeQa=null;'+$js+'.then(v=>window.sbNativeQa=v).catch(e=>window.sbNativeQa={error:String(e)});true')
     $script:nightQa=$view.CoreWebView2.ExecuteScriptAsync('window.sbNativeQa')
    }else{$script:until=[datetime]::UtcNow.AddSeconds(20)}
   }
   if($NightPreviewVerify -and $script:nightQa -and $script:nightQa.IsCompleted){
    if($script:nightQa.IsFaulted){throw $script:nightQa.Exception.GetBaseException()}
    if($script:nightQa.Result -and $script:nightQa.Result -ne 'null'){
      $checks=$script:nightQa.Result|ConvertFrom-Json
      if(!$checks -or $checks.error){throw ('Night preview browser checks failed: '+$script:nightQa.Result)}
      $checks|Add-Member -NotePropertyName closeChoices -NotePropertyValue ([bool](Get-OwlCloseChoice -Inspect))
      $script:nightQaCloseChoice='Cancel';$form.Close()
      $checks|Add-Member -NotePropertyName cancelLeavesOpen -NotePropertyValue ([bool]($form.Visible -and !$form.IsDisposed))
      $script:nightQaCloseChoice='No';$form.Close()
      $checks|Add-Member -NotePropertyName trayHidden -NotePropertyValue ([bool](!$form.Visible -and $script:owlTray -and $script:owlTray.Visible))
      if($script:owlMenu){$script:owlMenu.Items[0].PerformClick()}
      $checks|Add-Member -NotePropertyName trayReturn -NotePropertyValue ([bool]($form.Visible -and !$script:owlTray.Visible))
      $script:result=$checks|ConvertTo-Json -Compress
      $script:nightQaCloseChoice='Yes';$form.Close();return
    }
    $script:nightQa=$view.CoreWebView2.ExecuteScriptAsync('window.sbNativeQa')
   }
   return
  }
  if($Live -and $script:stage -eq 'live'){
   Read-SbSecurity

   if($script:liveStateJob -and $script:liveStateJob.IsCompleted){
    try{
     $state=$script:liveStateJob.Result|ConvertFrom-Json
     if($state -and $state.token -gt 0 -and $state.token -ne $script:token){
      $script:token=[int]$state.token
      $script:collecting=[bool]$state.active
      if(!$script:collecting){Stop-SbThermal;if($LiveLog){[IO.File]::WriteAllText($LiveLog+'.stopack','stopped')}}
      else{$script:lastRead=[datetime]::MinValue}
     }
    }catch{}
    $script:liveStateJob=$null
   }
   if(!$script:liveStateJob -and ([datetime]::UtcNow-$script:lastLiveState).TotalMilliseconds -gt 480){
    $script:lastLiveState=[datetime]::UtcNow
    $script:liveStateJob=$view.CoreWebView2.ExecuteScriptAsync('typeof liveEnabled==="boolean"?{active:liveEnabled,token:generation}:null')
   }

   if($script:lastOwlPoll -lt [datetime]::UtcNow.AddSeconds(-1)){
    $script:lastOwlPoll=[datetime]::UtcNow
    Sync-OwlActions
   }
   Complete-SbPcInfo
   Complete-SbRowIcons
   Update-NightOpt
   Update-SbPeaks
   if(!$NightObserve -or $script:collecting -or $script:sbProcJob){Update-SbProcesses}
   if($NightObserveVerify){
    if([datetime]::UtcNow -gt $script:observeUntil){throw 'Read-only observation verification timed out'}
    if($script:observeQa -and $script:observeQa.IsCompleted){
     if($script:observeQa.IsFaulted){throw $script:observeQa.Exception.GetBaseException()}
     if($script:observeQa.Result -and $script:observeQa.Result -ne 'null'){
      $res=$script:observeQa.Result|ConvertFrom-Json
      $res|Add-Member -NotePropertyName noHostMutation -NotePropertyValue ([bool](!$script:autoCpuProc -and !$script:cpuPilot -and !$script:sbPawnInstaller -and !$script:sbSensorReg -and !$script:secProcess -and !$script:owlFile))
      $script:result=$res|ConvertTo-Json -Compress -Depth 5;$script:owlQuit=$true;$form.Close();return
     }
     $script:observeQa=$null
    }
    if(!$script:observeQa){$script:observeQa=$view.CoreWebView2.ExecuteScriptAsync('window.sbObserveQa')}
   }
   Update-SbReportDiagnostic
   Read-SbThermal
   if($ThermalVerify -and $script:thReported -and !$script:collecting -and $script:thProcess.HasExited){if($LiveLog){[IO.File]::WriteAllText($LiveLog+'.closed','true')};$timer.Stop()}
   if($ThermalVerify -and $script:thSent -ge 2 -and !$script:thVerifyJob){
     $script:thVerifyJob=$view.CoreWebView2.ExecuteScriptAsync('(()=>{const value=document.querySelector("#dial .dialCenter b").textContent;const visible=/^\d+°?C?$/.test(value);document.querySelector("#toggle").click();return {visible,value,off:document.querySelector("#toggle").getAttribute("aria-pressed")==="false"};})()')
   }
   if($ThermalVerify -and $script:thVerifyJob -and $script:thVerifyJob.IsCompleted -and !$script:thReported){$script:thReported=$true
     $script:result=$script:thVerifyJob.Result
     if($LiveLog){[IO.File]::WriteAllText($LiveLog+'.verify', $script:result)}; if(!$script:collecting){Stop-SbThermal;if($LiveLog){[IO.File]::WriteAllText($LiveLog+'.stopack','stopped')}}
     if(!$script:collecting){Stop-SbThermal}
   }
   if($script:collectJob -and $script:collectJob.IsCompleted){
    try{
     $out=$script:reader.EndInvoke($script:collectJob)
     if($out.Count -eq 1){
      $line=[string]$out[0];$sample=$line|ConvertFrom-Json
      if($script:collecting -and $sample.token -eq $script:token){
       $sample|Add-Member -NotePropertyName thermalStatus -NotePropertyValue $script:thStatus -Force
       if($Live){Update-SbSensorLink;$script:thLatest=Read-SbStartupSensor;$script:thStatus=if($script:thLatest -and $null -ne $script:thLatest.temp){"ready"}else{"unavailable"}}
       if($script:thLatest -and [Math]::Abs($sample.ts-$script:thLatest.ts) -le 5000){$sample.temp=$script:thLatest.temp;if($null -ne $sample.temp){$script:thSent++};$f=$script:thLatest.clockMHz;if($null -ne $f -and $f -ge 100 -and $f -le 10000 -and $script:thLatest.clockCount -gt 0){$sample.clockMHz=[int]$f}}
       if(!$NightObserve){Add-OwlSample $sample}
       $line=$sample|ConvertTo-Json -Compress
       $view.CoreWebView2.PostWebMessageAsJson($line)
       if($LiveLog){[IO.File]::AppendAllText($LiveLog,$line+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))}
      }
     }
    }finally{$script:collectJob=$null}
   }
   if($script:collecting -and !$script:collectJob -and ([datetime]::UtcNow-$script:lastRead).TotalSeconds -ge 2.5){
    $script:lastRead=[datetime]::UtcNow
    $script:reader.Commands.Clear()
    [void]$script:reader.AddScript($script:collectorText).AddArgument($script:token)
    $script:collectJob=$script:reader.BeginInvoke()
   }
  }

  if($script:autoCpuProc -and !$NightObserve){
   $sf=Join-Path $script:autoCpuRun 'samples.jsonl'
   if([DateTime]::UtcNow -ge $script:liveCpuNextSync){
    $script:liveCpuNextSync=[DateTime]::UtcNow.AddSeconds(2)
    if(Test-Path -LiteralPath $sf){
     try{
      $sampleLine=Get-Content -LiteralPath $sf -Encoding UTF8 -Tail 1
      if($sampleLine -and $sampleLine -ne $script:liveCpuLastSample){$view.CoreWebView2.PostWebMessageAsJson((@{liveCpuSample=($sampleLine|ConvertFrom-Json)}|ConvertTo-Json -Depth 7 -Compress));$script:liveCpuLastSample=$sampleLine}
     }catch{}
    }
   }
   $ev=Join-Path $script:autoCpuRun 'events.jsonl'
   $line=if(Test-Path -LiteralPath $ev){Get-Content -LiteralPath $ev -Encoding UTF8 -Tail 1}
   if($AutoLaunchSmoke -and $line){
    try{$phase=($line|ConvertFrom-Json).state}catch{$phase=''}
    if(!$script:autoSmokeStop -and $phase -in 'running','waiting'){
     $script:autoSmokeStop=$true
     [void]$view.CoreWebView2.ExecuteScriptAsync('(()=>{const b=document.querySelector("#toggle");let n=0;const stop=()=>{if(!b.disabled)b.click();else if(n++<15)setTimeout(stop,60);};stop();})()')
    }
    if($phase -eq 'stopped' -and $script:autoSmokeStop -and $script:autoCpuProc.HasExited -and $script:autoCpuProc.ExitCode -eq 0){
     $script:result='PASS: launch without click, stop from page, no priority changes';$form.Close();return
    }
   }
   if($script:autoCpuProc.HasExited){
    if($Live){Sync-OwlActions}
    $final='failed';try{if(($line|ConvertFrom-Json).state -eq 'stopped'){$final='stopped'}}catch{}
    $view.CoreWebView2.PostWebMessageAsJson((@{autoObserve=@{state=$final}}|ConvertTo-Json -Compress))
    $script:autoCpuProc.Dispose();$script:autoCpuProc=$null
   }elseif($line -and $line -ne $script:autoCpuLast){
    try{$view.CoreWebView2.PostWebMessageAsJson((@{autoObserve=($line|ConvertFrom-Json)}|ConvertTo-Json -Compress));$script:autoCpuLast=$line}catch{}
   }
  }
  if($script:cpuPilot -and $script:cpuPilot.HasExited){
   $out=Join-Path $script:cpuPilotDir 'result.json'
   $script:cpuPilot.WaitForExit();$ok=$script:cpuPilot.ExitCode -eq 0
   $script:cpuPilot.Dispose();$script:cpuPilot=$null
   try{
    if(![IO.File]::Exists($out)){throw 'Worker produced no result'}
    $data=[IO.File]::ReadAllText($out)|ConvertFrom-Json
    if(@($data.Trials).Count -ne 4 -or @($data.Trials|Where-Object {$_.Restored -ne $true}).Count -ne 0){throw 'Restore unverified'}
    Send-CpuPilot 'done' $data
   }catch{if($CpuPilotSmoke){Write-Host $_.Exception.Message};Send-CpuPilot 'failed'}
   if($CpuPilotSmoke){$script:cpuUi=$view.CoreWebView2.ExecuteScriptAsync('document.querySelector("#cpuPilotStatus").dataset.state');}
  }
  if($CpuPilotSmoke -and $script:cpuUi -and $script:cpuUi.IsCompleted){
   $value=$script:cpuUi.Result;$script:cpuUi=$null
   if($value -in '"done"','"failed"'){$script:result=$value;$form.Close();return}
   $script:cpuUi=$view.CoreWebView2.ExecuteScriptAsync('document.querySelector("#cpuPilotStatus").dataset.state')
  }
  if($script:stage -eq 'controls-smoke'){
   if($script:controlsJob -and $script:controlsJob.IsCompleted){
    $value=$script:controlsJob.Result;$script:controlsJob=$null
    if($value -and $value -ne 'null'){
     $j=$value|ConvertFrom-Json
     $j|Add-Member -NotePropertyName closeDialog ([bool](Get-OwlCloseChoice -Inspect))
     $j|Add-Member -NotePropertyName trayHideRestore -NotePropertyValue ([bool]$script:trayQa)
     $script:result=$j|ConvertTo-Json -Compress;$form.Close();return
    }
   }
   if(!$script:controlsJob){$script:controlsJob=$view.CoreWebView2.ExecuteScriptAsync('window.owlQa')}
  }
  if($script:stage -eq 'motion'){
    if($script:motionRead -and $script:motionRead.IsCompleted){
      $v=$script:motionRead.Result;$script:motionRead=$null
      if($v -and $v -ne 'null'){$script:result=$v;$form.Close();return}
    }
    if(!$script:motionRead){$script:motionRead=$view.CoreWebView2.ExecuteScriptAsync('window.motionQa')}
  }
  if($script:stage -eq 'verify' -and $script:verify.IsCompleted){
   if($script:verify.IsFaulted){throw $script:verify.Exception.GetBaseException()}
   $script:result=$script:verify.Result
   $form.Close()
  }
 }catch{$script:result=$_.Exception.GetBaseException().Message;$script:owlQuit=$true;if($LiveLog){[IO.File]::AppendAllText($LiveLog+'.error',$script:result)};$form.Close()}
})
$form.Add_FormClosed({if($NightPreviewVerify -and $script:nightQaCloseChoice -eq 'Yes'){$script:nightQaExited=$true};if($script:secProcess){try{if(!$script:secProcess.HasExited){$script:secProcess.Kill()}}catch{};$script:secProcess.Dispose()};if($script:sbProcWorker){$script:sbProcWorker.Dispose()};if($script:pcInfoWorker){$script:pcInfoWorker.Stop();$script:pcInfoWorker.Dispose()};if($script:rowIconWorker){$script:rowIconWorker.Stop();$script:rowIconWorker.Dispose()};Close-OwlControls;if(!$NightObserve -and $script:autoCpuRun){try{[IO.File]::WriteAllText((Join-Path $script:autoCpuRun 'stop'),'')}catch{}};if($script:cpuPilot){$script:cpuPilot.Dispose()};$timer.Stop();$timer.Dispose();Stop-SbThermal;$view.Dispose();if($script:reader){$script:reader.Dispose()};if($script:worker){$script:worker.Dispose()}})
if($Smoke){$form.ShowInTaskbar=$false;$form.Opacity=0};if($MotionSmoke){$form.ShowInTaskbar=$false;$form.StartPosition='Manual';$form.Location=[Drawing.Point]::new(-12000,-12000)}
if($NightObserveVerify -or $NightPreviewVerify -or $CpuPilotSmoke){$form.ShowInTaskbar=$false;$form.Opacity=0}
if($ControlsSmoke){$form.ShowInTaskbar=$false;$form.Opacity=0}
if($AutoLaunchSmoke){$form.ShowInTaskbar=$false;$form.Opacity=0}
if($NightPreview -or ($Live -and !$ThermalVerify -and !$ClockCompare) -or $ControlsSmoke){[Windows.Forms.Application]::Run($form)}else{[void]$form.ShowDialog()}
if($ControlsSmoke){$script:result;try{$z=$script:result|ConvertFrom-Json;if(!$z -or $z.error -or @($z.PSObject.Properties|Where-Object {$_.Value -ne $true}).Count){exit 2}}catch{exit 2}}
if($AutoLaunchSmoke){$script:result;if($script:result -notlike 'PASS:*'){exit 2}}
if($CpuPilotSmoke){$script:result;if($script:result -ne '"done"'){exit 2}}
if($Smoke){
 $script:result
 try{$j=$script:result|ConvertFrom-Json;if(!$j -or @($j.PSObject.Properties).Count -ne 9 -or @($j.PSObject.Properties|Where-Object {$_.Value -ne $true}).Count -gt 0){exit 2}}
 catch{exit 2}
}

if($Live){'LIVE_RESULT: '+$script:result}

if($MotionSmoke){
 $script:result
 try{
  $r=$script:result|ConvertFrom-Json
  foreach($mode in 'normal','reduced'){if(!$r.$mode){exit 2};foreach($check in 'drift','rocking','same','settled','fixed','stopped','missing','glass','aqua','clockSweep','clockStopped'){if($r.$mode.$check -ne $true){exit 2}}}
 }catch{exit 2}
}
if($NightPreviewVerify){
 try{$z=$script:result|ConvertFrom-Json;if(!$z -or $z.error){throw 'Browser verification failed'};$z|Add-Member -NotePropertyName completeExit -NotePropertyValue ([bool]$script:nightQaExited);$z|ConvertTo-Json -Compress;if(@($z.PSObject.Properties).Count -ne 11 -or @($z.PSObject.Properties|Where-Object Value -ne $true).Count){exit 2}}
 catch{$script:result;exit 2}
}
if($NightObserveVerify){try{$x=$script:result|ConvertFrom-Json;if(!$x -or $x.error -or !$x.noHostMutation -or !$x.checks -or @($x.checks.PSObject.Properties).Count -ne 13 -or @($x.checks.PSObject.Properties|Where-Object Value -ne $true).Count){exit 2}}catch{exit 2}}