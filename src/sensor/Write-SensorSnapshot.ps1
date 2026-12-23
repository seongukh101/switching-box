function Select-SbCpuTemperature($sensors,[bool]$amd){
 $labels=if($amd){@('Core (Tdie)','Core (Tctl/Tdie)','CPU (Tdie)','CPU (Tctl/Tdie)','Tdie','Tctl/Tdie','CPU Package')}else{@('CPU Package')}
 foreach($label in $labels){
  foreach($s in $sensors){
   if([string]$s.SensorType -ne 'Temperature' -or $s.Name -ne $label -or $null -eq $s.Value){continue}
   $value=[double]$s.Value
   if($value -gt 0 -and $value -le 125){return [pscustomobject]@{value=$value;source=$label}}
  }
 }
 return $null
}

$ErrorActionPreference='Stop'
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
if(!( [Security.Principal.WindowsPrincipal]::new($id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) )){exit 10}
$dest=Join-Path $PSScriptRoot 'Sensor.json'
$tmp=Join-Path $PSScriptRoot 'Sensor.new'
$encoding=[Text.UTF8Encoding]::new($false)
$c=$null
try{
 [void][Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'ThermalLib\LibreHardwareMonitorLib.dll'))
 $c=[LibreHardwareMonitor.Hardware.Computer]::new();$c.IsCpuEnabled=$true;$c.Open()
 while($true){
  $temps=@();$clocks=@();$cores=@{}
  foreach($cpu in $c.Hardware){
   if([string]$cpu.HardwareType -ne 'Cpu'){continue}
   $cpu.Update()
   $chosen=Select-SbCpuTemperature $cpu.Sensors ([string]$cpu.Identifier -match '^/amdcpu/'); if($chosen){$temps+=$chosen}
   foreach($s in $cpu.Sensors){
    if($null -eq $s.Value){continue}
    $value=[double]$s.Value
    if([string]$s.SensorType -ne 'Clock' -or $s.Name -notmatch '^(?:CPU )?(?:P-Core|E-Core|Core) #?\d+$' -or $value -lt 100 -or $value -gt 10000){continue}
    $key=[string]$s.Identifier
    if(!$cores.ContainsKey($key)){$cores[$key]=$true;$clocks+=$value}
   }
  }
  $sample=$temps | Sort-Object value -Descending | Select-Object -First 1; $val=if($sample){$sample.value}else{$null}
  $mhz=if($clocks.Count){[math]::Round(($clocks|Measure-Object -Average).Average)}else{$null}
  $json=@{ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();temp=$val;kind='CPU Package';clockMHz=$mhz;clockCount=$clocks.Count;sensorSchema=3;tempSource=$sample.source}|ConvertTo-Json -Compress
  try{
   [IO.File]::WriteAllText($tmp,$json,$encoding)
   if([IO.File]::Exists($dest)){[IO.File]::Replace($tmp,$dest,[NullString]::Value)}else{[IO.File]::Move($tmp,$dest)}
  }catch [IO.IOException]{}
  Start-Sleep -Milliseconds 2000
 }
}catch{exit 1}
finally{if($c){try{$c.Close()}catch{}}}
