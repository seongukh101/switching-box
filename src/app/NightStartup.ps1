function Get-NightStartupPaths([string]$Folder){
 if([string]::IsNullOrWhiteSpace($Folder)){throw 'Startup folder unavailable'}
 $base=[IO.Path]::GetFullPath($Folder)
 $item=Get-Item -LiteralPath $base -Force -ErrorAction Stop
 if(!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unexpected Startup folder'}
 @{
  own=(Join-Path $base 'Switching Box - Night Optimization v20.lnk')
  control=(Join-Path $base 'Switching Box - Night Control Room.lnk')
  owl=(Join-Path $base 'Switching Box Owl Controls v18.lnk')
 }
}
function Get-NightStartupKind([string]$Path,[string]$Launcher,[string[]]$Previous,[object]$Shell){
 # Literal inspection, then check both the full expected target and exact launch argument.
 $entry=Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
 if(!$entry){return 'missing'}
 if($entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)){return 'foreign'}
 try{
  $link=$Shell.CreateShortcut($Path)
  if(!$link.TargetPath -or $link.Arguments -cne '--startup'){return 'foreign'}
  $candidate=[IO.Path]::GetFullPath($link.TargetPath)
  if($candidate -ieq $Launcher){return 'own'}
  if($candidate -iin $Previous){return 'legacy'}
 }catch{}
 'foreign'
}
function Get-NightStartupState([string]$Folder,[string]$Launcher,[string]$ProjectRoot){
 $files=Get-NightStartupPaths $Folder
 $target=[IO.Path]::GetFullPath($Launcher)
 $previous=@{
  own=@('SwitchingBox.NightOptimization-v20\payload\OwlDashboard.Launcher.exe','SwitchingBox.NightOptimization-v21-AutoStart\payload\OwlDashboard.Launcher.exe','SwitchingBox.NightOptimization-v22-StartupMigration\payload\OwlDashboard.Launcher.exe','SwitchingBox.NightOptimization-v23-SlitGlass\payload\OwlDashboard.Launcher.exe')
  control=@('SwitchingBox.Owl.Dev-NightControlRoom-LiveStartup\NightControlRoom.Live.exe')
  owl=@('SwitchingBox.ReleaseCandidate-NaturalWater-v18\payload\OwlDashboard.Launcher.exe','SwitchingBox.ThermalControl-v19\payload\OwlDashboard.Launcher.exe')
 }
 $shell=New-Object -ComObject WScript.Shell
 $found=@{};$legacy=@();$foreign=@()
 foreach($key in @('own','control','owl')){
  $known=@($previous[$key]|ForEach-Object {[IO.Path]::GetFullPath((Join-Path $ProjectRoot $_))})
  if($key -eq 'own'){$known+=,[IO.Path]::GetFullPath((Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SwitchingBox.NightOptimization.Installer.v24\OwlDashboard.Launcher.exe'))}
  $kind=Get-NightStartupKind $files[$key] $target $known $shell
  # A current target at a noncanonical, known older name is a duplicate we can migrate.
  if($key -ne 'own' -and $kind -eq 'own'){$kind='legacy'}
  $found[$key]=$kind
  if($kind -eq 'legacy'){$legacy+=,$files[$key]}
  if($kind -eq 'foreign'){$foreign+=,$files[$key]}
 }
 @{enabled=($found.own -eq 'own');blocked=($foreign.Count -gt 0 -and $found.own -ne 'own');legacy=$legacy;foreign=$foreign;found=$found;files=$files}
}
function Assert-NightStartupCommitted($Current){
 if(!$Current.enabled -or $Current.legacy.Count -ne 0 -or $Current.foreign.Count -ne 0){throw 'Startup verification failed'}
}
function Set-NightStartupState([string]$Folder,[string]$Launcher,[string]$ProjectRoot,[string]$BackupRoot,[bool]$Enabled){
 $target=[IO.Path]::GetFullPath($Launcher)
 if(![IO.File]::Exists($target)){throw 'Launcher unavailable'}
 $gate=[Threading.Mutex]::new($false,'Local\SwitchingBox.NightStartup.Change')
 $held=$false
 try{
  try{$held=$gate.WaitOne(3000)}catch [Threading.AbandonedMutexException]{$held=$true}
  if(!$held){throw 'Startup registration is busy'}
  $before=Get-NightStartupState $Folder $target $ProjectRoot
  if(!$Enabled){
   if($before.enabled){[IO.File]::Delete($before.files.own)}
   return (Get-NightStartupState $Folder $target $ProjectRoot)
  }
  if($before.foreign.Count -gt 0 -or ($before.enabled -and !$before.legacy.Count)){return $before}
  $backupBase=[IO.Path]::GetFullPath($BackupRoot)
  $startupBase=[IO.Path]::GetFullPath($Folder).TrimEnd('\')
  if($backupBase.TrimEnd('\') -ieq $startupBase -or $backupBase.StartsWith(($startupBase+'\'),[StringComparison]::OrdinalIgnoreCase)){throw 'Backup location is in Startup'}
  [void][IO.Directory]::CreateDirectory($backupBase)
  $b=Get-Item -LiteralPath $backupBase -Force
  if($b.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected backup folder'}
  $backup=Join-Path $backupBase ([guid]::NewGuid().ToString('N'))
  [void][IO.Directory]::CreateDirectory($backup)
  $temp=Join-Path $backup 'prepared.lnk'
  $moves=[Collections.Generic.List[object]]::new()
  $installed=$false
  try{
   $w=New-Object -ComObject WScript.Shell
   if(!$before.enabled){
    $link=$w.CreateShortcut($temp)
    $link.TargetPath=$target;$link.Arguments='--startup';$link.WorkingDirectory=[IO.Path]::GetDirectoryName($target)
    $link.Description='스위칭 박스 야간 관제실 · 로그인 시작'
    $link.Save()
    if((Get-NightStartupKind $temp $target @() $w) -ne 'own'){throw 'Prepared shortcut did not verify'}
   }
   foreach($oldPath in $before.legacy){
    $current=Get-NightStartupState $Folder $target $ProjectRoot
    if($current.foreign.Count -or $oldPath -notin $current.legacy){throw 'Startup entries changed during migration'}
    $saved=Join-Path $backup ((Split-Path -Leaf $oldPath)+'.bak')
    $hash=(Get-FileHash -LiteralPath $oldPath -ErrorAction Stop).Hash
    [IO.File]::Move($oldPath,$saved)
    $moves.Add(@{old=$oldPath;saved=$saved;hash=$hash})
    if((Get-FileHash -LiteralPath $saved -ErrorAction Stop).Hash -ne $hash){throw 'Backup verification failed'}
   }
   if(!$before.enabled){
    [IO.File]::Move($temp,$before.files.own)
    $installed=$true
   }
   $after=Get-NightStartupState $Folder $target $ProjectRoot
   Assert-NightStartupCommitted $after
   return $after
  }catch{
   $cause=$_
   $rollbackErrors=[Collections.Generic.List[string]]::new()
   if($installed){
    try{
     if((Get-NightStartupKind $before.files.own $target @() $w) -ne 'own'){throw 'New startup entry changed unexpectedly'}
     [IO.File]::Delete($before.files.own)
    }catch{$rollbackErrors.Add($_.Exception.Message)}
   }
   for($i=$moves.Count-1;$i -ge 0;$i--){
    $m=$moves[$i]
    try{
     if((Get-FileHash -LiteralPath $m.saved -ErrorAction Stop).Hash -ne $m.hash){throw 'Backup changed'}
     [IO.File]::Move($m.saved,$m.old)
     if((Get-FileHash -LiteralPath $m.old -ErrorAction Stop).Hash -ne $m.hash){throw 'Restore mismatch'}
    }catch{$rollbackErrors.Add($_.Exception.Message)}
   }
   if($rollbackErrors.Count){throw [InvalidOperationException]::new('StartupRollbackIncomplete')}
   throw $cause
  }finally{
   if([IO.File]::Exists($temp)){try{[IO.File]::Delete($temp)}catch{}}
   try{if([IO.Directory]::Exists($backup) -and !@([IO.Directory]::EnumerateFileSystemEntries($backup)).Count){[IO.Directory]::Delete($backup)}}catch{}
  }
 }finally{if($held){$gate.ReleaseMutex()};$gate.Dispose()}
}
function Send-NightStartupOption([Nullable[bool]]$Enabled=$null){
 if($NightObserveVerify){Send-Owl @{nightStartup=@{enabled=$false;blocked=$false;message='기본 꺼짐 · 검수에서는 등록하지 않아요.'}};return}
 $launcher=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'OwlDashboard.Launcher.exe'))
 $projectRoot=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
 $folder=[Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)
 $backup=Join-Path $env:LOCALAPPDATA 'SwitchingBox.NightOptimization.v25\StartupBackups'
 try{
  $state=if($null -eq $Enabled){Get-NightStartupState $folder $launcher $projectRoot}else{Set-NightStartupState $folder $launcher $projectRoot $backup $Enabled}
  $message=if($state.foreign.Count -and !$state.enabled){'자동 시작 항목의 대상을 확인할 수 없어 기존 설정을 그대로 뒀어요.'}elseif($state.enabled){'다음 로그인부터 트레이에서 자동 최적화를 시작해요.'}else{'기본 꺼짐 · 체크하면 다음 로그인부터 트레이에서 시작해요.'}
  Send-Owl @{nightStartup=@{enabled=[bool]$state.enabled;blocked=[bool]$state.blocked;message=$message}}
 }catch{
  $err=$_.Exception.Message
  $recheck=$null
  try{$recheck=Get-NightStartupState $folder $launcher $projectRoot}catch{}
  $message=if($err -eq 'StartupRollbackIncomplete'){'자동 시작 설정을 완전히 복원하지 못했어요. 이전 설정은 백업으로 남겼어요.'}else{'자동 시작 설정을 변경하지 못했어요. 다시 시도해 주세요.'}
  Send-Owl @{nightStartup=@{enabled=$(if($recheck){[bool]$recheck.enabled}else{$null});blocked=(!$recheck -or $recheck.blocked -or $err -eq 'StartupRollbackIncomplete');message=$message}}
 }
}
