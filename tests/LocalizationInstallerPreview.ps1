param([string]$Root)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$exe=Join-Path $Root 'RC-Build\SwitchingBoxSetup.exe'
$asm=[Reflection.Assembly]::LoadFile($exe)
$t=$asm.GetType('Setup')
$st=$t.GetNestedType('Screen',[Reflection.BindingFlags]::NonPublic)
$lf=$t.GetField('languageOverride',[Reflection.BindingFlags]'NonPublic,Static')
$ctor=$st.GetConstructor([Reflection.BindingFlags]'Public,NonPublic,Instance',$null,[Type[]]@([bool],[bool]),$null)
foreach($en in $false,$true){
 $lf.SetValue($null,$en)
 foreach($remove in $false,$true){
  $f=$ctor.Invoke([object[]]@($remove,$true))
  try{
   $f.StartPosition="Manual";$f.Location=[Drawing.Point]::new(-12000,-12000);$f.ShowInTaskbar=$false;$f.Show();[Windows.Forms.Application]::DoEvents();$f.Refresh();[Windows.Forms.Application]::DoEvents()
   $labels=@($f.Controls | Where-Object {$_.Text})
   $expected=if($en){if($remove){'Uninstall'}else{'Install'}}else{if($remove){'제거'}else{'설치'}}
   if(!($labels|Where-Object {$_.Text -eq $expected -and $_.Enabled -eq $false})){throw 'Preview action not disabled'}
   $name=($(if($en){'en'}else{'ko'}))+'-setup-'+$(if($remove){'remove'}else{'install'})+'.png'
   $bmp=[Drawing.Bitmap]::new($f.Width,$f.Height)
   try{$f.DrawToBitmap($bmp,[Drawing.Rectangle]::new(0,0,$bmp.Width,$bmp.Height));$bmp.Save((Join-Path (Join-Path $Root 'Localization-QA') $name),[Drawing.Imaging.ImageFormat]::Png)}finally{$bmp.Dispose()}
   ("{0}: preview action disabled; controls {1}" -f $name,$labels.Count)
  }finally{$f.Dispose()}
 }
}