$ErrorActionPreference='Stop'
function Read-LocalClass([string]$Name,[string[]]$Properties){
 try { @{ok=$true;rows=@(Get-CimInstance -ClassName $Name -Property $Properties -OperationTimeoutSec 3 -ErrorAction Stop)} }
 catch { @{ok=$false;rows=@()} }
}
function Clean-Model($value){
 $s=([string]$value -replace '\s+',' ').Trim()
 if($s.Length -gt 140){$s=$s.Substring(0,140)}
 $s
}
function Read-UpdateDate($value){
 if($value -is [datetime]){$d=$value}
 else{
  $s=([string]$value).Trim();if(!$s){return $null}
  $d=[datetime]::MinValue
  if(![datetime]::TryParse($s,[Globalization.CultureInfo]::CurrentCulture,[Globalization.DateTimeStyles]::None,[ref]$d) -and ![datetime]::TryParse($s,[Globalization.CultureInfo]::GetCultureInfo('en-US'),[Globalization.DateTimeStyles]::None,[ref]$d)){
    try{if($s -notmatch '^[0-9A-Fa-f]{14,16}$'){return $null};$d=[datetime]::FromFileTimeUtc([Convert]::ToInt64($s,16))}
    catch{return $null}
  }
 }
 if($d.Year -lt 2000 -or $d -gt [datetime]::Now.AddDays(1)){return $null}
 $d.ToString('yyyy-MM-dd',[Globalization.CultureInfo]::InvariantCulture)
}
$cpu=Read-LocalClass Win32_Processor @('Name')
$modules=Read-LocalClass Win32_PhysicalMemory @('Capacity','SMBIOSMemoryType')
$arrays=Read-LocalClass Win32_PhysicalMemoryArray @('Use','MaxCapacityEx','MaxCapacity')
$video=Read-LocalClass Win32_VideoController @('Name','PNPDeviceID')
$fix=Read-LocalClass Win32_QuickFixEngineering @('HotFixID','InstalledOn')
$models=@($cpu.rows | ForEach-Object {Clean-Model $_.Name} | Where-Object {$_} | Sort-Object -Unique)
$ddr=@{18='DDR';19='DDR2';24='DDR3';26='DDR4';27='LPDDR';28='LPDDR2';29='LPDDR3';30='LPDDR4';34='DDR5';35='LPDDR5'}
$known=@($modules.rows | ForEach-Object {$ddr[[int]$_.SMBIOSMemoryType]} | Where-Object {$_} | Sort-Object -Unique)
$valid=@($modules.rows | Where-Object {$_.Capacity -gt 0})
$installed=if($valid.Count -gt 0 -and $valid.Count -eq $modules.rows.Count){[math]::Round((($valid | Measure-Object Capacity -Sum).Sum/1GB),1)}else{$null}
$max=$null
$main=@($arrays.rows | Where-Object {[int]$_.Use -eq 3})
if($null -ne $installed -and $main.Count -gt 0){
 $caps=@(foreach($a in $main){if($a.MaxCapacityEx -gt 0){[double]$a.MaxCapacityEx}elseif($a.MaxCapacity -gt 0 -and $a.MaxCapacity -lt 2147483648){[double]$a.MaxCapacity}})
 if($caps.Count -eq $main.Count){$upper=[math]::Round((($caps|Measure-Object -Sum).Sum/1MB),1);if($upper -ge $installed){$max=$upper}}
}
$gpus=@($video.rows | Where-Object {$_.PNPDeviceID -match '^(PCI|ACPI|USB)\\' -and $_.Name -and $_.Name -notmatch '(?i)remote|virtual|basic display|mirror|indirect|parsec|displaylink'} | Sort-Object PNPDeviceID -Unique | ForEach-Object {Clean-Model $_.Name} | Group-Object | ForEach-Object {@{name=$_.Name;count=$_.Count}})
$updates=@($fix.rows | Where-Object {$_.HotFixID -match '^KB\d+$'} | ForEach-Object {@{kb=$_.HotFixID.ToUpperInvariant();date=(Read-UpdateDate $_.InstalledOn)}} | Sort-Object -Property @{Expression={$_.date};Descending=$true},@{Expression={$_.kb};Descending=$true} | Select-Object -First 3)
$historyRead=$fix.ok
if($updates.Count -lt 1){
 try{
  $session=New-Object -ComObject Microsoft.Update.Session
  $searcher=$session.CreateUpdateSearcher()
  $searcher.Online=$false
  $n=$searcher.GetTotalHistoryCount()
  if($n -gt 0){
   $seen=@{}
   $updates=@(foreach($x in $searcher.QueryHistory(0,[math]::Min($n,60))){
    if([int]$x.Operation -ne 1 -or [int]$x.ResultCode -ne 2 -or $x.Title -notmatch '\bKB\d+\b'){continue}
    $kb=$Matches[0].ToUpperInvariant();if($seen.ContainsKey($kb)){continue}
    $seen[$kb]=$true
    @{kb=$kb;date=(Read-UpdateDate $x.Date)}
    if($seen.Count -ge 3){break}
   })
  }
  $historyRead=$true
 }catch{}
}
$osBuild=$null
try{
 $os=Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction Stop
 if([string]$os.CurrentBuildNumber -match '^\d{4,6}$' -and $os.UBR -is [ValueType]){
  $osBuild=[string]$os.CurrentBuildNumber+'.'+[string]$os.UBR
 }
}catch{}

$restart=$null
try{
 $wu=Test-Path -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired' -ErrorAction Stop
 $cbs=Test-Path -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending' -ErrorAction Stop
 $restart=[bool]($wu -or $cbs)
}catch{}
@{state='ok';cpu=$models;memory=@{types=$known;installed=$installed;max=$max};gpus=$gpus;updates=@{read=$historyRead;items=$updates;restart=$restart;build=$osBuild}} | ConvertTo-Json -Depth 7 -Compress
