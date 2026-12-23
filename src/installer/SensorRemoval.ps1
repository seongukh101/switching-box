$ErrorActionPreference='Stop'
function Invoke-SensorRemoval($get,$matches,$stop,$remove,$wait,$clean,$verify,$stage) {
 $phase=21
 try {
  & $stage 1
  $t=& $get
  if($null -ne $t){
   if(!(& $matches $t)){return 22}
   & $stage 2
   $phase=23
   & $stop $t
   & $remove
   if($null -ne (& $get)){return 23}
  }
  & $stage 3
  $phase=24
  if(!(& $wait)){return 24}
  & $stage 4
  $phase=25
  & $clean
  & $stage 5
  $phase=26
  if(!(& $verify) -or $null -ne (& $get)){return 26}
  return 0
 } catch {
  if($_.Exception.GetBaseException() -is [UnauthorizedAccessException]){return 27}
  return $phase
 }
}
function Remove-OwnedSensorFiles([string]$root,[string[]]$libraries,[scriptblock]$ownerIsTrusted) {
 try {$di=Get-Item -LiteralPath $root -Force -ErrorAction Stop} catch [System.Management.Automation.ItemNotFoundException]{return}
 if(!$di.PSIsContainer -or ($di.Attributes -band [IO.FileAttributes]::ReparsePoint) -or !(& $ownerIsTrusted $root)){throw 'Unexpected sensor directory'}
 $lib=Join-Path $root 'ThermalLib'
 $known=@('Owl.SensorHost.exe','Write-SensorSnapshot.ps1','Sensor.json','Sensor.new','TaskAcl-v2.ok')
 $children=@(Get-ChildItem -LiteralPath $root -Force)
 $files=@()
 foreach($item in $children){
  if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link'}
  if($item.Name -eq 'ThermalLib' -and $item.PSIsContainer){
   foreach($dll in Get-ChildItem -LiteralPath $lib -Force){
    if($dll.PSIsContainer -or ($dll.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $dll.Name -notin $libraries){throw 'Unexpected library'}
    $files+=@($dll.FullName)
   }
  } elseif(!$item.PSIsContainer -and $item.Name -in $known){$files+=@($item.FullName)}
  else {throw 'Unexpected sensor file'}
 }
 foreach($file in $files){
  for($i=0;;$i++){
   try{[IO.File]::Delete($file);break}
   catch {if($i -ge 9 -or ($_.Exception.GetBaseException().HResult -band 65535) -notin 32,33){throw};Start-Sleep -Milliseconds 200}
  }
 }
 if([IO.Directory]::Exists($lib)){[IO.Directory]::Delete($lib,$false)}
 [IO.Directory]::Delete($root,$false)
}
# Production sensor adapters.
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
if(!([Security.Principal.WindowsPrincipal]::new($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){exit 27}
$sid=$id.User.Value
if($sid -ne $expectedSid -or $sid -notmatch '^S-1-[0-9]+(?:-[0-9]+)+$'){exit 28}
$pipe=$null;$writer=$null
try{
 $pipe=[IO.Pipes.NamedPipeClientStream]::new('.',$progressPipe,[IO.Pipes.PipeDirection]::Out,[Security.Principal.TokenImpersonationLevel]::Identification)
 $pipe.Connect(3000)
 $writer=[IO.StreamWriter]::new($pipe);$writer.AutoFlush=$true
} catch {}
$report={param($n) if($writer){try{$writer.WriteLine($n)}catch{}}}
try{
 & $report 1
 $taskName='SwitchingBox-FullPilotSensor-v18-'+$sid
 $root=Join-Path ([Environment]::GetFolderPath('ProgramFiles')) ('SwitchingBox.FullPilotSensor.v18-'+$sid)
 $hostFile=Join-Path $root 'Owl.SensorHost.exe'
 $svc=New-Object -ComObject Schedule.Service
 $svc.Connect();$folder=$svc.GetFolder('\')
 $get={try{$folder.GetTask($taskName)}catch{if($_.Exception.GetBaseException().HResult -ne -2147024894){throw}}}
 $matches={
  param($t)
  $a=$t.Definition.Actions
  if($a.Count -ne 1){return $false}
  $act=$a.Item(1)
  return ($act.Type -eq 0 -and [Environment]::ExpandEnvironmentVariables($act.Path.Trim('"')) -ieq $hostFile -and !([string]$act.Arguments).Trim())
 }
 $stop={param($t) if($t.State -in 2,4){$t.Stop(0)}}
 $remove={$folder.DeleteTask($taskName,0)}
 $wait={
  for($j=0;$j -lt 12;$j++){
   $live=@(Get-Process -Name 'Owl.SensorHost' -ErrorAction SilentlyContinue | Where-Object {try{!$_.HasExited -and (!$_.Path -or $_.Path -ieq $hostFile)}catch{$false}})
   if(!$live.Count){return $true}
   Start-Sleep -Milliseconds 250
  }
  return $false
 }
 $clean={Remove-OwnedSensorFiles $root $allowedLibraries {param($p) (Get-Acl -LiteralPath $p -ErrorAction Stop).GetOwner([Security.Principal.SecurityIdentifier]).Value -eq 'S-1-5-32-544'}}
 $verify={try{$null=Get-Item -LiteralPath $root -Force -ErrorAction Stop;return $false}catch [System.Management.Automation.ItemNotFoundException]{return $true}}
 $result=Invoke-SensorRemoval $get $matches $stop $remove $wait $clean $verify $report
} catch {$result=21}
finally{if($writer){$writer.Dispose()}elseif($pipe){$pipe.Dispose()}}
exit $result