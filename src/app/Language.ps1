# UI language preference for the independent v25 development version. No engine changes.
function Get-SbLocale([string]$Preference, [string]$WindowsLanguage){
 if($Preference -in @('ko','en')){return $Preference}
 if($WindowsLanguage -match '^ko(-|$)'){return 'ko'}
 return 'en'
}
$script:sbLocaleFile=Join-Path $env:LOCALAPPDATA ('SwitchingBox.NightOptimization.v25\Language'+$(if($NightObserveVerify -or $MotionSmoke){'.QA'}else{''})+'.txt')
$script:sbPreference='auto'
try{if([IO.File]::Exists($script:sbLocaleFile)){$v=[IO.File]::ReadAllText($script:sbLocaleFile).Trim();if($v -in @('auto','ko','en')){$script:sbPreference=$v}}}catch{}
$script:sbLocale=Get-SbLocale $script:sbPreference ([Globalization.CultureInfo]::CurrentUICulture.Name)
$script:sbStrings=@{}
try{if($script:sbLocale -eq 'en'){ $data=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Language.en.json') -Raw -Encoding UTF8|ConvertFrom-Json; foreach($p in $data.PSObject.Properties){$script:sbStrings[$p.Name]=[string]$p.Value}}}catch{}
function SbText([string]$Text){
 if($script:sbLocale -eq 'en' -and $script:sbStrings.ContainsKey($Text)){return $script:sbStrings[$Text]}
 return $Text
}
function Set-SbLanguage([string]$Preference){
 if($Preference -notin @('auto','ko','en')){return $false}
 if($NightObserveVerify -or $MotionSmoke){return $false}
 try{
  [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($script:sbLocaleFile))
  [IO.File]::WriteAllText($script:sbLocaleFile,$Preference,[Text.UTF8Encoding]::new($false))
  $script:sbPreference=$Preference
  return $true
 }catch{return $false}
}