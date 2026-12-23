
[CmdletBinding()]
param([ValidateSet('Enable','Disable')][string]$Mode,[string]$ExpectedSid,[switch]$RemoveFiles)
$ErrorActionPreference='Stop'
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
if(!( [Security.Principal.WindowsPrincipal]::new($id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) )){exit 10}
$sid=$id.User.Value
if($sid -ne $ExpectedSid){exit 15}
if($sid -notmatch '^S-1-[0-9]+(?:-[0-9]+)+$'){exit 11}
$task='SwitchingBox-FullPilotSensor-v18-'+$sid
$root=Join-Path ([Environment]::GetFolderPath('ProgramFiles')) ('SwitchingBox.FullPilotSensor.v18-'+$sid)
try{
 if($Mode -eq 'Disable'){
  $old=Get-ScheduledTask -TaskName $task -TaskPath '\' -ErrorAction SilentlyContinue
  if($old){Stop-ScheduledTask -InputObject $old -ErrorAction SilentlyContinue;Unregister-ScheduledTask -InputObject $old -Confirm:$false};$receipt=Join-Path $root "TaskAcl-v2.ok";if(Test-Path -LiteralPath $receipt){Remove-Item -LiteralPath $receipt -Force}
  if($RemoveFiles -and [IO.Directory]::Exists($root)){
   $di=Get-Item -LiteralPath $root -Force
   $adm='S-1-5-32-544'
   if(($di.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-Acl -LiteralPath $root).GetOwner([Security.Principal.SecurityIdentifier]).Value -ne $adm){exit 13}
   $lib=Join-Path $root 'ThermalLib'
   if(Test-Path -LiteralPath $lib){
    if((Get-Item -LiteralPath $lib -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){exit 13}
    foreach($content in Get-ChildItem -LiteralPath $lib -File -Filter '*.dll'){if($content.Attributes -band [IO.FileAttributes]::ReparsePoint){exit 13};[IO.File]::Delete($content.FullName)}
    if(!(@([IO.Directory]::EnumerateFileSystemEntries($lib)).Count)){[IO.Directory]::Delete($lib,$false)}
   }
   foreach($f in 'Owl.SensorHost.exe','Write-SensorSnapshot.ps1','Sensor.json','Sensor.new'){[IO.File]::Delete((Join-Path $root $f))}
   if(!(@([IO.Directory]::EnumerateFileSystemEntries($root)).Count)){[IO.Directory]::Delete($root,$false)}
  }
  exit 0
 }
 if(!(Test-Path -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\PawnIO')){exit 12}
 if(!(Test-Path -LiteralPath $root)){
  $null=New-Item -Path $root -ItemType Directory -ErrorAction Stop
  $acl=[Security.AccessControl.DirectorySecurity]::new()
  $acl.SetAccessRuleProtection($true,$false)
  $admins=[Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
  $system=[Security.Principal.SecurityIdentifier]::new('S-1-5-18')
  $acl.SetOwner($admins)
  foreach($entry in @(@($admins,'FullControl'),@($system,'FullControl'),@($id.User,'ReadAndExecute'))){
   $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($entry[0],$entry[1],'ContainerInherit,ObjectInherit','None','Allow'))
  }
  Set-Acl -LiteralPath $root -AclObject $acl
 } 
 $admins=[Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
 $item=Get-Item -LiteralPath $root -Force
 $acl=Get-Acl -LiteralPath $root
 if(!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or !$acl.AreAccessRulesProtected -or $acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne $admins.Value){exit 13}
 $trusted=@($admins.Value,'S-1-5-18')
 $mutationMask=0x0D0156
 foreach($rule in $acl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])){
  if($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin $trusted -and ([int]$rule.FileSystemRights -band $mutationMask)){exit 13}
 }
 if(Get-ChildItem -LiteralPath $root -Recurse -Force | Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}){exit 13}
 foreach($child in Get-ChildItem -LiteralPath $root -Recurse -Force){
  $childAcl=Get-Acl -LiteralPath $child.FullName
  if($childAcl.GetOwner([Security.Principal.SecurityIdentifier]).Value -notin $trusted){exit 13}
  foreach($rule in $childAcl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])){
   if($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin $trusted -and ([int]$rule.FileSystemRights -band $mutationMask)){exit 13}
  }
 }
 $lib=Join-Path $root 'ThermalLib'
 if(!(Test-Path -LiteralPath $lib)){$null=New-Item -Path $lib -ItemType Directory}
 $libs=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'ThermalLib') -File -Filter '*.dll')
 if(!$libs -or 'LibreHardwareMonitorLib.dll' -notin $libs.Name){exit 14}
 foreach($f in $libs){Copy-Item -LiteralPath $f.FullName -Destination $lib -Force}
 foreach($f in 'Owl.SensorHost.exe','Write-SensorSnapshot.ps1'){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination $root -Force}
 foreach($child in Get-ChildItem -LiteralPath $root -Recurse -Force){
  $childAcl=Get-Acl -LiteralPath $child.FullName
  $childAcl.SetOwner($admins)
  Set-Acl -LiteralPath $child.FullName -AclObject $childAcl
 }
 $svc=New-Object -ComObject Schedule.Service
 $svc.Connect()
 $folder=$svc.GetFolder('\')
 $d=$svc.NewTask(0)
 $d.RegistrationInfo.Description='Switching Box CPU temperature and frequency only'
 $d.Principal.UserId=$sid
 $d.Principal.LogonType=3
 $d.Principal.RunLevel=1
 $d.Settings.DisallowStartIfOnBatteries=$false
 $d.Settings.StopIfGoingOnBatteries=$false
 $d.Settings.ExecutionTimeLimit='PT0S'
 $d.Settings.MultipleInstances=2
 $t=$d.Triggers.Create(9);$t.UserId=$sid
 $a=$d.Actions.Create(0);$a.Path=Join-Path $root 'Owl.SensorHost.exe';$a.WorkingDirectory=$root
 $receipt=Join-Path $root 'TaskAcl-v2.ok'
 if(Test-Path -LiteralPath $receipt){Remove-Item -LiteralPath $receipt -Force}
 # CREATE_OR_UPDATE | DONT_ADD_PRINCIPAL_ACE. No user ACE, including on update.
 $registered=$folder.RegisterTaskDefinition($task,$d,22,$sid,$null,3,'O:BAG:BAD:P(A;;GA;;;SY)(A;;GA;;;BA)')
 try{
  $sd=[Security.AccessControl.RawSecurityDescriptor]::new($registered.GetSecurityDescriptor(7))
  if($sd.Owner.Value -notin $trusted -or !($sd.ControlFlags -band [Security.AccessControl.ControlFlags]::DiscretionaryAclProtected) -or $sd.DiscretionaryAcl.Count -ne 2){throw 'Unexpected scheduled task ownership or DACL.'}
  foreach($ace in $sd.DiscretionaryAcl){
   if($ace.SecurityIdentifier.Value -notin $trusted -or $ace.AceType -ne [Security.AccessControl.AceType]::AccessAllowed){throw 'Unexpected scheduled task ACE.'}
  }
  $actual=$registered.Definition.Actions
  if($actual.Count -ne 1 -or $actual.Item(1).Path -ne $a.Path -or $actual.Item(1).WorkingDirectory -ne $root -or $actual.Item(1).Arguments){throw 'Unexpected elevated action.'}
  [void]$registered.Run($null)
  [IO.File]::WriteAllText($receipt,'verified')
 }catch{
  try{$registered.Stop(0)}catch{}
  $folder.DeleteTask($task,0)
  throw
 }
 exit 0
}catch{exit 20}
