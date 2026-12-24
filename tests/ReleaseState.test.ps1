$ErrorActionPreference='Stop'
$root=(Get-Location).Path
$qa=Join-Path $root ('Localization-QA\state-'+[guid]::NewGuid().ToString('N'));[void][IO.Directory]::CreateDirectory($qa)
$env:LOCALAPPDATA=$qa
[Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::GetCultureInfo('ko-KR')
[Threading.Thread]::CurrentThread.CurrentUICulture=[Globalization.CultureInfo]::GetCultureInfo('en-US')
$NightObserveVerify=$false;$MotionSmoke=$false
$language=Join-Path $root 'src\app\Language.ps1'
. $language
if($script:sbLocale -ne 'en'){throw 'Mixed UI/regional culture failed'}
if(!(Set-SbLanguage 'ko')){throw 'Save Korean failed'}
. $language
if($script:sbLocale -ne 'ko'){throw 'Korean restart failed'}
if(!(Set-SbLanguage 'auto')){throw 'Save system failed'}
. $language
if($script:sbLocale -ne 'en'){throw 'System restart failed'}
if(Set-SbLanguage 'ja'){throw 'Invalid preference accepted'}
$NightObserveVerify=$true;. $language
if(Set-SbLanguage 'ko'){throw 'QA wrote language'}
$NightObserveVerify=$false
. (Join-Path $root 'src\app\NightStartup.ps1')
$start=Join-Path $qa 'Startup';$backup=Join-Path $qa 'Backups'
[void][IO.Directory]::CreateDirectory($start)
$launcher=Join-Path $root 'RC-Build\payload\OwlDashboard.Launcher.exe'
$legacy=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SwitchingBox.NightOptimization.Installer.v24\OwlDashboard.Launcher.exe'
$paths=Get-NightStartupPaths $start
$w=New-Object -ComObject WScript.Shell
$l=$w.CreateShortcut($paths.own);$l.TargetPath=$legacy;$l.Arguments='--startup';$l.Save()
$before=Get-NightStartupState $start $launcher $qa
if($before.legacy.Count -ne 1 -or $before.blocked){throw 'v24 startup detection failed'}
$after=Set-NightStartupState $start $launcher $qa $backup $true
if(!$after.enabled -or $after.legacy.Count -or $after.foreign.Count){throw 'v24 startup migration failed'}
if(!(Get-ChildItem -LiteralPath $backup -Recurse -File -Filter '*.bak')){throw 'Backup absent'}
$off=Set-NightStartupState $start $launcher $qa $backup $false
if($off.enabled){throw 'Disable failed'}
$l=$w.CreateShortcut($paths.own);$l.TargetPath=Join-Path $env:WINDIR 'notepad.exe';$l.Arguments='--startup';$l.Save()
$hash=(Get-FileHash -LiteralPath $paths.own).Hash
$unknown=Set-NightStartupState $start $launcher $qa $backup $true
if(!$unknown.blocked -or (Get-FileHash -LiteralPath $paths.own).Hash -ne $hash){throw 'Foreign link changed'}
'PASS: mixed culture; preference round trip; QA blocked preference; v24 startup migration, backup, disable, unknown preservation; only temporary shortcut files.'
