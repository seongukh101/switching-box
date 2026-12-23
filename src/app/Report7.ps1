
function Get-SbReportData([datetimeoffset]$Now=[datetimeoffset]::Now){
 $cut=$Now.AddDays(-7).ToUnixTimeMilliseconds();$end=$Now.ToUnixTimeMilliseconds()
 $sets=[Collections.Generic.List[object]]::new();$partial=$false
 $legacy=Join-Path $env:LOCALAPPDATA 'SwitchingBox.Owl.Dev-LiveCPU-Async\Reports'
 foreach($root in @((Get-OwlReportRoot),(Join-Path $env:LOCALAPPDATA 'SwitchingBox.NightOptimization.v23\Reports'),(Join-Path $env:LOCALAPPDATA 'SwitchingBox.NightOptimization.v21\Reports'),(Join-Path $env:LOCALAPPDATA 'SwitchingBox.Owl.Dev-Report7d\Reports'),$legacy)){
  if(!(Test-Path -LiteralPath $root -PathType Container)){continue}
  try{
   if((Get-Item -LiteralPath $root).Attributes -band [IO.FileAttributes]::ReparsePoint){$partial=$true;continue}
   $files=@(Get-ChildItem -LiteralPath $root -File -Filter '*.jsonl' | Where-Object {$_.LastWriteTimeUtc -ge $Now.UtcDateTime.AddDays(-7)} | Sort-Object LastWriteTimeUtc -Descending)
   if($files.Count -gt 96){$partial=$true}
   foreach($f in ($files | Select-Object -First 96)){
    if($f.Length -gt 600KB -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint)){$partial=$true;continue}
    $matched=$false;$rows=[Collections.Generic.List[object]]::new();$invalid=$false
    foreach($line in [IO.File]::ReadLines($f.FullName,[Text.Encoding]::UTF8)){
     try{
      $e=$line|ConvertFrom-Json -ErrorAction Stop
      if($e.ts -isnot [long] -or $e.ts -gt $end -or $e.kind -notin 'cpu','ram','applied','restored','candidate-selected','failed','skipped-guard','skipped-candidate'){continue}
      if($e.ts -ge $cut){$matched=$true}
      $rows.Add(@{ts=$e.ts;kind=$e.kind;text=([string]$e.text).Substring(0,[math]::Min(280,([string]$e.text).Length));detail=$e.detail})
     }catch{$invalid=$true}
    }
    if($matched){
     $sorted=@($rows.ToArray() | Sort-Object {$_.ts});if($sorted.Count -gt 600){$partial=$true}
     $sets.Add(@{id=$f.BaseName;start=$sorted[0].ts;end=$sorted[-1].ts;rows=@($sorted|Select-Object -Last 600)})
    }
    if($invalid){$partial=$true}
   }
  }catch{$partial=$true}
 }
 $count=$sets.Count
 @{sessions=@($sets.ToArray()|Sort-Object {$_.end} -Descending|Select-Object -First 28);partial=($partial -or $count -gt 28);asOf=$end}
}
$script:sbReportJob=$null
$script:sbReportWorker=$null
$script:sbTrend=@{}
function Start-SbReportDiagnostic($cmd){
 if($script:sbReportJob){Send-Owl @{reportBusy=$true};return}
 $path=''
 if($cmd -eq 'report-file'){
  $picker=[Windows.Forms.OpenFileDialog]::new()
  try{
   $picker.Title='현재 점유를 확인할 로컬 파일';$picker.CheckFileExists=$true;$picker.Multiselect=$false
   if($picker.ShowDialog($form) -ne [Windows.Forms.DialogResult]::OK){Send-Owl @{reportDiag=@{mode='file';state='cancelled'}};return}
   $path=$picker.FileName
  }finally{$picker.Dispose()}
  try{if($path -notmatch '^[A-Za-z]:\\' -or ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($path))).DriveType -ne [IO.DriveType]::Fixed){throw 'Not fixed'}}catch{Send-Owl @{reportDiag=@{mode='file';state='unavailable'}};return}
 }
 $script:sbReportWorker=[PowerShell]::Create()
 $file=Join-Path $PSScriptRoot 'Read-ReportDiagnostics.ps1'
 [void]$script:sbReportWorker.AddCommand($file).AddArgument($cmd.Substring(7)).AddArgument($path)
 $script:sbReportMode=$cmd.Substring(7);$script:sbDeadline=[datetime]::UtcNow.AddSeconds(15)
 $script:sbReportJob=$script:sbReportWorker.BeginInvoke()
}
function Update-SbReportDiagnostic{
 if(!$script:sbReportJob){return}
 if(!$script:sbReportJob.IsCompleted){
  if([datetime]::UtcNow -ge $script:sbDeadline -and $script:sbDeadline -ne [datetime]::MaxValue){
   $script:sbDeadline=[datetime]::MaxValue
   [void]$script:sbReportWorker.BeginStop($null,$null)
   Send-Owl @{reportDiag=@{mode=$script:sbReportMode;state='unavailable'}}
  }
  return
 }
 $timedOut=$script:sbDeadline -eq [datetime]::MaxValue
 try{
  $d=@($script:sbReportWorker.EndInvoke($script:sbReportJob))[0]
  if(!$d){throw 'Missing result'}
  if($d.mode -eq 'trend' -and $d.state -eq 'ok'){
   $now=[datetimeoffset]::UtcNow.ToUnixTimeMilliseconds();$next=@{};$suspects=@()
   foreach($p in $d.rows){
    $key=$p.key;$series=@($script:sbTrend[$key] | Where-Object {($_.ts -ge $now-900000)})
    if(!$series.Count -or $now-$series[-1].ts -ge 30000){$series+=@(@{ts=$now;b=$p.bytes;h=$p.handles})}
    $series=@($series|Select-Object -Last 3);$next[$key]=$series
    if($series.Count -eq 3 -and $series[2].ts-$series[0].ts -ge 60000){
     $mem=$series[0].b -lt $series[1].b -and $series[1].b -lt $series[2].b -and $series[2].b-$series[0].b -ge 32MB
     $handles=$series[0].h -lt $series[1].h -and $series[1].h -lt $series[2].h -and $series[2].h-$series[0].h -ge 100
     if($mem -or $handles){$suspects+=@(@{app=$p.app;memoryMiB=[math]::Round(($series[2].b-$series[0].b)/1MB,1);handleDelta=$series[2].h-$series[0].h})}
    }
   }
   $script:sbTrend=$next;$d.rows=@($suspects|Select-Object -First 40)
  }
  if(!$timedOut){Send-Owl @{reportDiag=$d}}
 }catch{if(!$timedOut){Send-Owl @{reportDiag=@{mode=$script:sbReportMode;state='unavailable'}}}}
 finally{$script:sbReportWorker.Dispose();$script:sbReportWorker=$null;$script:sbReportJob=$null}
}
