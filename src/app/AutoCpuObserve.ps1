param([switch]$Verify,[switch]$AudioVerify,[switch]$ObserveOnly,[string]$Owner,[long]$OwnerStart,[string]$Run)
$ErrorActionPreference='Stop'
function Exclusion($share,$total,$frontOk,$recent,$protected){
 if($total -lt 75){return 'system-under-75'}
 if($share -lt 5){return 'process-under-5'}
 if(!$frontOk){return 'foreground-unavailable'}
 if($recent){return 'foreground-family'}
 if($protected){return 'protected'}
 return ''
}
function WindowDuration($oldWindow,$start,$end,[bool]$above){
 $entries=@($oldWindow|Where-Object {$_ -and $_.End -gt ($end-3)})
 if($entries.Count -and ($entries[-1].End -lt ($start-0.10))){$entries=@()}
 $entries+=@{Start=$start;End=$end;Above=$above}
 $seconds=0.;$miss=0.
 foreach($entry in $entries){
  $dt=[Math]::Max([double]0,([double]$entry.End-[Math]::Max([double]$entry.Start,[double]($end-3))))
  if($entry.Above){$seconds+=$dt}else{$miss+=$dt}
 }
 if($miss -gt 0.8){$entries=@(@{Start=$start;End=$end;Above=$above});$seconds=if($above){$end-$start}else{0}}
 @{Entries=$entries;Seconds=$seconds}
}
function Pick-Candidate($rows,$total){
 if($total -lt 75){return}
 $rows | Where-Object {$_.Share -ge 5 -and $_.Known -and $_.Duration -ge 2 -and !$_.Foreground} | Sort-Object -Property { [double]$_.Share } -Descending | Select-Object -First 1
}
if($Verify){
 $a=@{Name='render';Share=18;Known=$true;Duration=2;Foreground=$false}
 if((Pick-Candidate @($a) 75).Name -ne 'render'){throw 'Boundary failed'}
 if(Pick-Candidate @($a) 74){throw 'System threshold failed'}
 foreach($key in 'Known','Duration','Share','Foreground'){
  $b=$a.Clone();$b[$key]=switch($key){'Known'{$false};'Duration'{1};'Share'{4.9};'Foreground'{$true}}
  if(Pick-Candidate @($b) 99){throw "Unexpected candidate: $key"}
 }
   $opened=@{Name='windowed';Share=5;Known=$true;Duration=2;Foreground=$false;Window=$true}
 if((Pick-Candidate @($opened) 75).Name -ne 'windowed'){throw 'Windowed candidate boundary failed'}
 if((Exclusion 20 90 $true $true $false) -ne 'foreground-family'){throw 'Foreground guard failed'}
 if((Exclusion 20 90 $true $false $true) -ne 'protected'){throw 'Protected-app guard failed'}
 $samples=@();$dur=0.;$t=0.
 foreach($tick in @($true,$true,$false,$true,$true)){$v=WindowDuration $samples $t ($t+0.5) $tick;$samples=$v.Entries;$dur=$v.Seconds;$t+=0.5}
 if($dur -lt 2){throw 'Single dip not bridged'}
 $jump=WindowDuration $samples 4.2 4.7 $true
 if($jump.Seconds -gt 0.51){throw 'Missing sample was credited'}
 $v=WindowDuration $samples 2.5 3.0 $false
 if($v.Seconds -gt 0){throw 'Too much low load counted'}
 'PASS: CPU selection including dwell, gaps, foreground/system guards';return
}
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class SbObserveNative {
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint wait,out IntPtr result);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 public struct Entry {
  public uint size,usage,id;public IntPtr heap;public uint module,threads,parent;public int priority;public uint flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
 }
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool Process32First(IntPtr h,ref Entry e);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool Process32Next(IntPtr h,ref Entry e);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 public static Dictionary<int,int> Parents() {
  var map=new Dictionary<int,int>();var handle=CreateToolhelp32Snapshot(2,0);
  if(handle.ToInt64()==-1)throw new System.ComponentModel.Win32Exception();
  try{var e=new Entry();e.size=(uint)Marshal.SizeOf(typeof(Entry));if(!Process32First(handle,ref e))throw new System.ComponentModel.Win32Exception();do{map[(int)e.id]=(int)e.parent;}while(Process32Next(handle,ref e));}
  finally{CloseHandle(handle);}return map;
 }
 [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
 [StructLayout(LayoutKind.Sequential)] public struct IO { public ulong reads,writes,other,readBytes,writeBytes,otherBytes; }
 [DllImport("kernel32.dll")] public static extern bool GetProcessIoCounters(IntPtr p,out IO counters);
}
"@
Add-Type -Path (Join-Path $PSScriptRoot 'AudioGuard.cs')
if($AudioVerify){
 $a=@([SbAudioGuard]::Active())
 [pscustomobject]@{Available=$true;ActiveProcessCount=$a.Count}|ConvertTo-Json -Compress;return
}
Add-Type -Path (Join-Path $PSScriptRoot 'CpuSampler.cs')
Add-Type -Path (Join-Path $PSScriptRoot 'SbYield.cs')
function Parent-Alive {
 try{$p=[Diagnostics.Process]::GetProcessById([int]$Owner);try{return !$p.HasExited -and $p.StartTime.ToUniversalTime().Ticks -eq $OwnerStart}finally{$p.Dispose()}}catch{return $false}
}
$me=[Diagnostics.Process]::GetCurrentProcess()
$protected='^(system|registry|lsass|csrss|wininit|winlogon|services|smss|svchost|dwm|explorer|taskmgr|powershell|pwsh|cmd|conhost|windowsterminal|msmpeng|nissrv|securityhealthservice|audiodg|systemsettings|applicationframehost|credentialuibroker|tiworker|trustedinstaller|mousocoreworker|usoclient|avp|avpui|kavfs|ekrn|avastsvc|avgsvc|mbamservice|sedservice|sentinelagent|csfalconservice|savservice)$'
$securityVendor='^(kaspersky|ahnlab|nprotect|touchen|wizvera|veraport|crosscert|raon|defender|crowdstrike|sentinelone|eset)'
function Descends($map,[int]$child,[int]$ancestor){
 for($k=0;$k -lt 64 -and $child -gt 0;$k++){
  if($child -eq $ancestor){return $true}
  if(!$map -or !$map.ContainsKey($child)){break}
  $parent=$map[$child]
  if($parent -le 0 -or $parent -eq $child){break}
  $q1=$null;$q2=$null
  try{
   $q1=[Diagnostics.Process]::GetProcessById($child);$q2=[Diagnostics.Process]::GetProcessById($parent)
   if($q2.StartTime -gt $q1.StartTime){break}
  }catch{break}finally{if($q1){$q1.Dispose()};if($q2){$q2.Dispose()}}
  $child=$parent
 }
 return $false
}
function ForegroundFamily($map,[int]$id,[int]$active){
 return $active -gt 0 -and ((Descends $map $id $active) -or (Descends $map $active $id))
}
function ForegroundInfo {
 $h=[SbObserveNative]::GetForegroundWindow();[int]$id=0
 [void][SbObserveNative]::GetWindowThreadProcessId($h,[ref]$id)
 @{handle=$h;id=$id}
}
function ProbeForeground($front){
 if(!$front.id -or $front.handle -eq [IntPtr]::Zero -or (ForegroundInfo).handle -ne $front.handle){return @{state='unavailable'}}
 $sw=[Diagnostics.Stopwatch]::StartNew();$result=[IntPtr]::Zero
 $ok=[SbObserveNative]::SendMessageTimeout($front.handle,0,[IntPtr]::Zero,[IntPtr]::Zero,0x23,40,[ref]$result)
 $errorCode=[Runtime.InteropServices.Marshal]::GetLastWin32Error();if((ForegroundInfo).handle -ne $front.handle){return @{state='switched'}}
 if($ok -eq [IntPtr]::Zero){return @{state=$(if($errorCode -eq 1460){'timeout'}else{'unavailable'});limitMs=40}}
 return @{state='reply';ms=[math]::Round($sw.Elapsed.TotalMilliseconds,2)}
}
function Telemetry($row){
 $f=Join-Path $Run 'samples.jsonl'
 $writer.Add($f,($row|ConvertTo-Json -Compress -Depth 6))
}
function Report($state,$cpu=0,$app='',$share=0,$why='',$attempt='',[int]$targetId=0,[long]$birth=0){
 $row=@{ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();state=$state;cpu=[Math]::Round([double]$cpu,1);app=$app;reason=$why;attempt=$attempt;share=[Math]::Round([double]$share,1)}
 if($targetId -gt 0){$row.targetId=$targetId;$row.birth=[string]$birth};$writer.Add((Join-Path $Run 'events.jsonl'),($row|ConvertTo-Json -Compress))
}
$writer=$null;$sampler=$null
try {
 if(!(Parent-Alive)){return}
 $watch=[Diagnostics.Stopwatch]::StartNew()
 $writer=[SbCpuLog]::new(0)
 $sampler=[SbCpuSampler]::new($watch,$me.SessionId,$me.Id,[int]$Owner,0,0,$false)
 $high=@{};$highGroup=@{};[long]$seq=0
 Report 'running';$mode='running'
 $lease=$null;$nextAction=0;$holdoff=@{};$oldWrites=@{};$tree=$null;$nextProbe=0
 function ReportLease($state,$cpu,$share,$why){
  $l=$lease;$row=@{ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();state=$state;cpu=[Math]::Round([double]$cpu,1);app=$l.Name;reason=$why;attempt=$l.Attempt;share=[Math]::Round([double]$share,1);targetId=$l.Id;birth=[string]$l.Birth;mode=$l.Mode;seconds=$l.Seconds}
  if($l.Applied){$row.keys=@($l.Set.Keys());$row.count=$row.keys.Count}
  if($state -eq 'restored'){$row.restored=$l.Set.Restored;$row.external=$l.Set.External;$row.children=$l.Set.Children}
  $writer.Add((Join-Path $Run 'events.jsonl'),($row|ConvertTo-Json -Compress -Depth 4))
 }
 function Original($x){
  if(!$x){return}
  if($x.Applied){$x.Set.Restore()}
  [IO.File]::WriteAllText($x.Status+'.done','done')
 }
 function Release($x){if($x){$x.Set.Dispose()}}
 function End-Lease($reason,$cpu){Original $lease;ReportLease 'restored' $cpu 0 $reason;Release $lease}
 function Skip-Lease($reason,$cpu){Original $lease;ReportLease $(if($lease.Mode -eq 'user'){'skipped-user'}else{'skipped-guard'}) $cpu 0 $reason;Release $lease}
 function Refuse($reason,$name=''){Report 'skipped-user' 0 $name 0 $reason}
 function Start-Lease($members,$mode,$seconds,$name,$key){
  # Every member is checked here and, separately, by the guard: live, same user, outside Windows, ordinary priority.
  $set=[SbYieldSet]::new()
  try{
   foreach($m in $members){[void]$set.Add([int]$m.Id,[long]$m.Birth,'')}
   if(!$set.Members.Count){throw 'No eligible process'}
   $attempt=[guid]::NewGuid().ToString('N');$ticket=Join-Path $Run ('restore-'+$attempt+'.txt');$guardStatus=Join-Path $Run ('restore-'+$attempt)
   $me.Refresh()
   [IO.File]::WriteAllText($ticket,$set.Ticket($me.Id,$me.StartTime.ToUniversalTime().Ticks,($seconds+6)*1000))
   $pi=[Diagnostics.ProcessStartInfo]::new((Join-Path $PSScriptRoot 'OwlRestoreGuard.exe'),('"{0}" "{1}"' -f $ticket,$guardStatus))
   $pi.UseShellExecute=$false;$pi.CreateNoWindow=$true
   $helper=[Diagnostics.Process]::Start($pi);$helper.Dispose()
   $first=$set.Members[0]
   $new=@{Set=$set;Id=$first.Id;Birth=$first.Birth;Key=$key;Name=$name;Attempt=$attempt;Status=$guardStatus;Mode=$mode;Seconds=$seconds;ReadyUntil=$watch.Elapsed.TotalSeconds+5;Applied=$false;ReadyLogged=$false;WaitReason=''}
   $set=$null;return $new
  }finally{if($set){$set.Dispose()}}
 }
 $request=$null;$requestUntil=0
 try{
 while((Parent-Alive) -and !(Test-Path -LiteralPath (Join-Path $Run 'stop'))){
  Start-Sleep -Milliseconds 120
  # A request comes from a button press in the dashboard: one app, named by process id and start time.
  $ask=Join-Path $Run 'yield'
  if([IO.File]::Exists($ask)){
   try{$text=[IO.File]::ReadAllText($ask);[IO.File]::Delete($ask);[IO.File]::Delete((Join-Path $Run 'yield-cancel'));if($text -match '^(\d{1,9}):(\d{1,19})$'){$request=@{Id=[int]$Matches[1];Birth=[long]$Matches[2]};$requestUntil=$watch.Elapsed.TotalSeconds+5}}catch{}
  }
  $groupMode=[IO.File]::Exists((Join-Path $Run 'group-on'))
  $batch=@($sampler.After($seq))
  if(!$batch.Count){
   if($lease -and $lease.Applied -and $watch.Elapsed.TotalSeconds-$at -gt 1.25){
    End-Lease 'sampler-timeout' 0;$lease=$null;$nextAction=$watch.Elapsed.TotalSeconds+1
   }
   continue
  }
  foreach($sample in $batch){
  if($sample.Seq -ne ($seq+1)){$high=@{};Report 'gap' 0 '' 0 'sample-buffer-overrun'}
  $seq=$sample.Seq;$at=$sample.At;$sampleStart=$sample.Start;$sampleSeconds=$sample.Span;$valid=$sample.Valid
  $total=if($valid){$sample.Cpu}else{0}
     $foreground=ForegroundInfo;$active=$foreground.id
  if($valid -and ($total -ge 75 -or $lease -or $request)){
   try{$tree=[SbObserveNative]::Parents()}catch{$tree=$null}
  }else{$tree=$null}
  foreach($key in @($holdoff.Keys)){if($holdoff[$key] -le $at){$holdoff.Remove($key)}}
  $frontName=''
  if($active -gt 0){
   try{$front=[Diagnostics.Process]::GetProcessById($active);try{$frontName=$front.ProcessName;}finally{$front.Dispose()}}catch{}
  }
  $next=@{};$rows=@();$newWrites=@{};$observations=@();$frontCpu=$null
  if($lease -and $lease.Applied){
   $alive=$lease.Set.Check();$cancel=Join-Path $Run 'yield-cancel'
   $sameApp=$frontName -eq $lease.Name -and ($lease.Name -eq 'msedge' -or ($lease.Mode -ne 'auto' -and $lease.Name -ne 'msedgewebview2'))
   $reason=if(!$alive){$lease.Set.EndReason()}elseif(!$valid -or !$tree -or !$active){'measurement-unavailable'}elseif($sameApp -or [SbCpuSampler]::InFront($sample,$tree,$lease.Set.Ids(),$active)){'foreground-changed'}elseif([IO.File]::Exists($cancel)){'user-cancelled'}elseif($request){'user-request'}elseif($at -ge $lease.End){'time-limit'}elseif($lease.Mode -ne 'user' -and $total -lt 65){'load-relieved'}else{''}
   if($reason){
    if([IO.File]::Exists($cancel)){[IO.File]::Delete($cancel)}
    End-Lease $reason $total;$lease=$null;$nextAction=$at+1;$mode='restored'
   }
  }
  if($request -and !$lease){
   $ask=$request
   if($at -ge $requestUntil){Refuse 'measurement-unavailable';$request=$null}
   elseif($valid -and $tree -and $active -gt 0){
    $request=$null
    $g=[SbCpuSampler]::Groups($sample,$tree,0)|Where-Object {$_.Ids.Contains($ask.Id) -and $sample.Points[$ask.Id].Birth -eq $ask.Birth}|Select-Object -First 1
    if(!$g){Refuse 'target-not-found'}
    elseif($g.Name -match $protected -or $g.Name -match $securityVendor){Refuse 'protected' $g.Name}
    elseif(($g.Name -eq $frontName -and $g.Name -ne 'msedgewebview2') -or [SbCpuSampler]::InFront($sample,$tree,$g.Ids.ToArray(),$active)){Refuse 'target-is-foreground' $g.Name}
    else{
     try{$lease=Start-Lease @($g.Ids|Select-Object -First 48|ForEach-Object {@{Id=$_;Birth=$sample.Points[$_].Birth}}) 'user' 60 $g.Name $g.Key}
     catch{Refuse 'not-eligible' $g.Name}
    }
   }
  }
  foreach($point in $sample.Points.GetEnumerator()){
   if($point.Value.Share -lt 3 -and !$high.ContainsKey(('{0}:{1}' -f $point.Key,$point.Value.Birth)) -and $point.Key -ne $active){continue}
   $p=$null
   try {
    $p=[Diagnostics.Process]::GetProcessById($point.Key)
    if($p.StartTime.ToUniversalTime().Ticks -ne $point.Value.Birth){continue}
    $key='{0}:{1}' -f $p.Id,$point.Value.Birth;$share=$point.Value.Share
         if($p.Id -eq $active){$frontCpu=[math]::Round($share,1)}
          $deny=$p.ProcessName -match $protected -or $p.ProcessName -match $securityVendor
     $focus=($p.Id -eq $active) -or (ForegroundFamily $tree $p.Id $active) -or ($p.ProcessName -eq 'msedge' -and $frontName -eq 'msedge')
     $frontOk=$active -gt 0 -and [bool]$tree
     $why=Exclusion $share $total $frontOk $focus $deny
     $obs=@{app=$p.ProcessName;share=[math]::Round($share,1);window=($p.MainWindowHandle -ne [IntPtr]::Zero);reason=$why}
     if($share -ge 3 -and $p.Id -ne $active){$observations+=$obs}
     if($why){
      if(!$focus -and !$deny -and $high.ContainsKey($key) -and $why -in 'system-under-75','process-under-5'){
       $soft=WindowDuration $high[$key] $sampleStart $at $false;$next[$key]=$soft.Entries
      }
      continue
     }
     $path=$p.Path
     if(!$path -or $path.StartsWith($env:windir+'\',[StringComparison]::OrdinalIgnoreCase) -or $p.PriorityClass -ne 'Normal'){$obs.reason='unverified-or-non-normal';continue}
     $io=New-Object 'SbObserveNative+IO'
     if([SbObserveNative]::GetProcessIoCounters($p.Handle,[ref]$io)){
      $newWrites[$key]=$io.writes
      $obs.io=if(!$oldWrites.ContainsKey($key)){'no-baseline'}elseif($oldWrites[$key] -ne $io.writes){'activity'}else{'unchanged'}
     }else{$obs.io='unavailable'}
     $w=WindowDuration $high[$key] $sampleStart $at $true
     $next[$key]=$w.Entries
     $obs.reason=if($holdoff.ContainsKey($key)){'candidate-holdoff'}elseif($w.Seconds -ge 2){'candidate'}else{'duration-under-2s'}
     if(!$holdoff.ContainsKey($key)){$rows+=@{Name=$p.ProcessName;Share=$share;Known=$true;Duration=$w.Seconds;Foreground=$false;Key=$key;Id=$p.Id;Start=$p.StartTime.ToUniversalTime().Ticks;Path=$path}}
}catch{}finally{if($p){$p.Dispose()}}
  }
  $high=$next;$oldWrites=$newWrites
  # Optional: one app split into several small processes, none of which is large enough by itself.
  $groupPick=$null;$nextGroup=@{}
  if($groupMode -and !$ObserveOnly){
   if($valid -and $tree -and $active -gt 0 -and $total -ge 75 -and !$lease){
    foreach($g in @([SbCpuSampler]::Groups($sample,$tree,0.5)|Where-Object {$_.Share -ge 5 -and $_.Ids.Count -ge 2}|Select-Object -First 4)){
     if($g.Name -match $protected -or $g.Name -match $securityVendor -or ($g.Name -eq $frontName -and $g.Name -ne 'msedgewebview2') -or [SbCpuSampler]::InFront($sample,$tree,$g.Ids.ToArray(),$active)){continue}
     $w=WindowDuration $highGroup[$g.Key] $sampleStart $at $true;$nextGroup[$g.Key]=$w.Entries
     if($w.Seconds -ge 2 -and !$groupPick -and !$holdoff.ContainsKey($g.Key)){$groupPick=$g}
    }
   }
   if($valid){foreach($key in @($highGroup.Keys)){if(!$nextGroup.ContainsKey($key)){$soft=WindowDuration $highGroup[$key] $sampleStart $at $false;if($soft.Seconds -gt 0){$nextGroup[$key]=$soft.Entries}}}}
  }
  $highGroup=$nextGroup
  if(!$valid -or $at -ge $nextProbe){
   $probe=if($valid -and !$ObserveOnly){ProbeForeground $foreground}else{@{state='unavailable'}}
   $top=@($observations|Sort-Object -Property { [double]$_.share } -Descending|Select-Object -First 4)
   $activeTarget=if($lease -and $lease.Applied){$lease.Name}else{''}
   $t=@{ts=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();cpu=$(if($valid){[math]::Round($total,1)}else{$null});front=$frontName;frontCpu=$frontCpu;response=$probe;active=$activeTarget;rows=$top;seq=$seq;intervalMs=[math]::Round($sampleSeconds*1000)}
   Telemetry $t
   $nextProbe=$at+2
  }
  if(!$valid -or $active -le 0){
   $gapReason=if(!$active){'foreground-unavailable'}elseif($sampleSeconds -gt 1.25){'cpu-sample-late'}else{'cpu-counter-invalid'}
   if($seq -gt 1 -and $mode -ne $gapReason){Report 'gap' 0 '' 0 $gapReason;$mode=$gapReason}
   if($lease -and !$lease.Applied -and $at -ge $lease.ReadyUntil){
    $holdoff[$lease.Key]=$at+8;Skip-Lease ('deadline-'+$gapReason) 0;$lease=$null
   }
   continue
  }
  $candidate=Pick-Candidate $rows $total
  if($lease -and $lease.Applied){continue}
  if($lease){
   $reason=''
   if($at -ge $lease.ReadyUntil){
    $reason=if(!$lease.ReadyLogged){'restore-guard-timeout'}elseif($lease.WaitReason){$lease.WaitReason}else{'deadline-no-safe-sample'}
   }
   elseif([IO.File]::Exists($lease.Status+'.failed')){$reason='restore-guard-failed'}
   elseif([IO.File]::Exists($lease.Status)){
    if(!$lease.ReadyLogged){
     $answer=@([IO.File]::ReadAllLines($lease.Status))
     if($answer[0] -ne 'ready'){$reason=$answer[0]}
     else{
      $lease.Set.Keep([int[]]@($answer|Select-Object -Skip 1));$lease.ReadyLogged=$true
      ReportLease 'guard-ready' $total 0 'rollback-armed'
     }
    }
    if(!$reason){
     $ids=$lease.Set.Ids();$fg=ForegroundInfo
     $newTree=$null;try{$newTree=[SbObserveNative]::Parents()}catch{}
     if(!$newTree -or !$fg.id){$lease.WaitReason='foreground-unavailable';continue}
     $nowName='';$nowFront=$null
     try{$nowFront=[Diagnostics.Process]::GetProcessById($fg.id);$nowName=$nowFront.ProcessName}catch{$lease.WaitReason='foreground-unavailable';continue}finally{if($nowFront){$nowFront.Dispose()}}
     $sameApp=$nowName -eq $lease.Name -and ($lease.Name -eq 'msedge' -or ($lease.Mode -ne 'auto' -and $lease.Name -ne 'msedgewebview2'))
     if(!$ids.Count){$reason='owner-unverified'}
     elseif($sameApp -or [SbCpuSampler]::InFront($sample,$newTree,$ids,$fg.id)){$reason='target-is-foreground'}
     elseif(!(Parent-Alive) -or [IO.File]::Exists((Join-Path $Run 'stop'))){$reason='process-state-changed'}
     elseif((ForegroundInfo).id -ne $fg.id){$lease.WaitReason='foreground-changed-during-check';continue}
     else{
      $latest=if($lease.Mode -eq 'user'){[pscustomobject]@{Reason='';Cpu=$total;Share=0}}
       elseif($lease.Mode -eq 'group'){$sampler.InstantGroup($ids,[long[]]@($lease.Set.Members|ForEach-Object Birth),0.85,$at)}
       else{$sampler.Instant($lease.Id,$lease.Birth,0.85,$at)}
      if($latest.Reason){
       $lease.WaitReason=$latest.Reason
       if($latest.Reason -eq 'process-replaced'){$reason=$latest.Reason}else{continue}
      }else{
       $lease.End=$watch.Elapsed.TotalSeconds+$lease.Seconds;$lease.Applied=$true
       if($lease.Set.Apply() -lt 1){Original $lease;$lease.Applied=$false;$reason='process-state-changed'}
       else{ReportLease 'applied' $latest.Cpu $latest.Share 'cpu-priority-lowered';$mode='applied'}
      }
     }
    }
   }
   if($reason){$holdoff[$lease.Key]=$at+8;Skip-Lease $reason $total;$lease=$null}
   continue
  }
  if($groupPick -and $at -ge $nextAction -and (!$candidate -or $groupPick.Share -gt $candidate.Share)){
   Report 'candidate-selected' $total $groupPick.Name $groupPick.Share 'eligible-group'
   try{$lease=Start-Lease @($groupPick.Ids|Select-Object -First 8|ForEach-Object {@{Id=$_;Birth=$sample.Points[$_].Birth}}) 'group' 6 $groupPick.Name $groupPick.Key}
   catch{Report 'skipped-precheck' $total $groupPick.Name $groupPick.Share 'precheck-failed';$holdoff[$groupPick.Key]=$at+8}
   continue
  }
  if(!$ObserveOnly -and $candidate -and $at -ge $nextAction -and $sampler.Fresh($candidate.Id,$candidate.Start,0.85,$at)){
   Report 'candidate-selected' $total $candidate.Name $candidate.Share 'eligible' '' $candidate.Id $candidate.Start
   try{$lease=Start-Lease @(@{Id=$candidate.Id;Birth=$candidate.Start}) 'auto' 6 $candidate.Name $candidate.Key}
   catch{
    Report 'skipped-precheck' $total $candidate.Name $candidate.Share 'precheck-failed' '' $candidate.Id $candidate.Start
    $holdoff[$candidate.Key]=$at+8
   }
  }else{if($mode -in 'cpu-sample-late','cpu-counter-invalid','foreground-unavailable','running'){Report 'waiting' $total;$mode='waiting'}}
 }
 }
 }finally{if($lease){if($lease.Applied){End-Lease 'stop-or-exit' 0}else{Skip-Lease 'stop-or-exit' 0}}}
 Report 'stopped'
}catch{if($writer){Report 'failed'};throw}finally{if($sampler){$sampler.Dispose()};if($writer){$writer.Dispose()}}