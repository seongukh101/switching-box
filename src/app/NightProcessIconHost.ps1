$script:rowIconWorker=$null;$script:rowIconTask=$null
$script:rowIconAllowed=@{}
$script:rowIconQuery={
 param([string]$Cpp,[object[]]$work)
 if(!('SbProcImageIcon' -as [type])){
  Add-Type -AssemblyName System.Drawing -ErrorAction Stop
  Add-Type -TypeDefinition $Cpp -ReferencedAssemblies 'System.dll','System.Core.dll','System.Drawing.dll' -ErrorAction Stop
 }
 $rows=@(foreach($row in $work){
  try {$png=[SbProcImageIcon]::Read([int]$row.pid,[long]$row.birth)}catch{$png=$null}
  @{key=$row.key;png=$png}
 })
 ConvertTo-Json -InputObject $rows -Depth 3 -Compress
}.ToString()
function Request-SbRowIcons($Keys){
 if($script:rowIconTask -or !$script:collecting -or !$form.Visible -or $form.WindowState -eq 'Minimized'){return}
 $items=@(foreach($k in @($Keys)|Select-Object -First 18){
  if($k -is [string] -and $k -match '^\d{1,9}:\d{1,19}$' -and $script:rowIconAllowed.ContainsKey($k)){$script:rowIconAllowed[$k]}
 } )
 if(!$items.Count){return}
 try{
  if(!$script:rowIconWorker){$script:rowIconWorker=[PowerShell]::Create()}
  $script:rowIconWorker.Commands.Clear()
  $code=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'NightProcessIcon.cs'))
  [void]$script:rowIconWorker.AddScript($script:rowIconQuery).AddArgument($code).AddArgument($items)
  $script:rowIconTask=$script:rowIconWorker.BeginInvoke()
 }catch{}
}
function Complete-SbRowIcons{
 if(!$script:rowIconTask -or !$script:rowIconTask.IsCompleted){return}
 try{
  $out=@($script:rowIconWorker.EndInvoke($script:rowIconTask))
  if($out.Count -eq 1 -and $script:collecting -and $form.Visible){
   $parsed=([string]$out[0])|ConvertFrom-Json
   $data=@(foreach($row in $parsed){if($row.key -and $script:rowIconAllowed.ContainsKey([string]$row.key)){$row}})
   Send-Owl @{processIcons=$data}
  }
 }catch{}
 finally{$script:rowIconTask=$null}
}
