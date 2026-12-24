
$script:lastOwlPoll=[datetime]::MinValue
$script:owlLast=$null
$script:owlRows=[Collections.Generic.List[object]]::new()
$script:owlSeen=0
$script:owlQuit=$false
$script:owlTray=$null
$script:owlMenu=$null
$script:owlFile=$null
$script:owlSession=[datetimeoffset]::Now
function Send-Owl($data){
 # Translate only known UI message fields, not process names, identifiers or stored evidence.
 foreach($key in @('nightStartup','startup','sensorSetup')){
  if($data[$key] -and $data[$key].message){$data[$key].message=SbText ([string]$data[$key].message)}
 }
 if($data.nightOptMessage){$data.nightOptMessage=SbText ([string]$data.nightOptMessage)}
 $view.CoreWebView2.PostWebMessageAsJson(($data|ConvertTo-Json -Compress -Depth 6))
}

function Get-OwlStartupPath{Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)) 'Switching Box Owl Controls v18.lnk'}
function Get-OwlAccountSid{[Security.Principal.WindowsIdentity]::GetCurrent().User.Value}
function Test-OwlLocalStartup{
 try{
  $path=Get-OwlStartupPath
  if(![IO.File]::Exists($path)){return $false}
  $link=(New-Object -ComObject WScript.Shell).CreateShortcut($path)
  return ($link.TargetPath -eq (Join-Path $PSScriptRoot 'OwlDashboard.Launcher.exe') -and $link.Arguments -eq '--startup')
 }catch{return $false}
}
function Send-OwlStartup($message=''){
 $enabled=$false
 if($Live -and !$ControlsSmoke){$enabled=Test-OwlLocalStartup}
 Send-Owl @{startup=@{enabled=$enabled;message=$message}}
}
function Set-OwlStartup([bool]$enabled){
 if(!$Live -or $ControlsSmoke -or $ThermalVerify){Send-OwlStartup '검수 중에는 Windows 설정을 변경하지 않아요.';return}
 try{
  $path=Get-OwlStartupPath
  if(!$enabled){
   if(Test-OwlLocalStartup){[IO.File]::Delete($path)}
   Send-OwlStartup '이 버전의 로그인 자동 실행을 껐어요.'
   return
  }
  if(Test-OwlLocalStartup){Send-OwlStartup;return}
  if([IO.File]::Exists($path)){
   Send-OwlStartup '다른 스위칭 박스 버전이 자동 실행에 등록돼 있어요. 기존 버전에서 먼저 꺼 주세요.'
   return
  }
  $link=(New-Object -ComObject WScript.Shell).CreateShortcut($path)
  $link.TargetPath=Join-Path $PSScriptRoot 'OwlDashboard.Launcher.exe'
  $link.Arguments='--startup';$link.WorkingDirectory=$PSScriptRoot;$link.IconLocation=(Join-Path $PSScriptRoot 'Owl.ico')+',0'
  $link.Save()
  if(!(Test-OwlLocalStartup)){throw 'Startup readback failed'}
  Send-OwlStartup '다음 로그인부터 트레이에서 자동으로 시작돼요.'
 }catch{Send-OwlStartup '자동 시작을 변경하지 못했어요.'}
}
function Initialize-OwlControls{
 if((!$Live -and !$NightPreview) -or $ThermalVerify){return}
 $form.Add_FormClosing({
  param($sender,$e)
  if($script:owlQuit -or $e.CloseReason -ne [Windows.Forms.CloseReason]::UserClosing){return}
  if($NightPreviewVerify){
   if(!$script:nightQaCloseChoice){return}
   $pick=$script:nightQaCloseChoice
  }else{$pick=Get-OwlCloseChoice}
  if($pick -eq 'Yes'){return}
  $e.Cancel=$true
  if($pick -ne 'No'){return}
  Hide-OwlWindow
 })
}
function Hide-OwlWindow{
  if(!$script:owlTray){
   $script:owlMenu=[Windows.Forms.ContextMenuStrip]::new()
   [void]$script:owlMenu.Items.Add((SbText '창 열기'),$null,{Show-OwlWindow})
   [void]$script:owlMenu.Items.Add((SbText '완전히 종료'),$null,{$script:owlQuit=$true;$form.Close()})
   $script:owlTray=[Windows.Forms.NotifyIcon]::new()
   $script:owlTray.Icon=$form.Icon;$script:owlTray.Text=if($NightObserve){(SbText '스위칭 박스 · 야간 관제실')}elseif($NightPreview){(SbText '스위칭 박스 · 야간 관제실 미리보기')}else{(SbText '스위칭 박스')};$script:owlTray.ContextMenuStrip=$script:owlMenu
   $script:owlTray.Add_DoubleClick({Show-OwlWindow})
  }
  $script:owlTray.Visible=$true
  $form.Hide()
  if($view.CoreWebView2){Send-Owl @{uiHidden=$true}}
}
function Show-OwlWindow{
 $form.Opacity=if($NightPreviewVerify){0}else{1};$form.ShowInTaskbar=!$NightPreviewVerify;$form.Show();$form.WindowState=[Windows.Forms.FormWindowState]::Normal
 [void]$form.Activate()
 if($script:owlTray){$script:owlTray.Visible=$false}
 if($view.CoreWebView2){Send-Owl @{uiHidden=$false}}
}
function Get-OwlReportRoot{Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SwitchingBox.NightOptimization.v25\Reports'}
function Add-OwlRow($kind,$message,$ts,$detail=$null){
 $row=@{kind=$kind;text=$message;ts=$ts};if($detail){$row.detail=$detail}
 $script:owlRows.Add($row)
 if($script:owlRows.Count -gt 150){$script:owlRows.RemoveAt(0)}
 try{
  if(!$script:owlFile){$dir=Get-OwlReportRoot;[void][IO.Directory]::CreateDirectory($dir);$script:owlFile=Join-Path $dir ($script:owlSession.ToString('yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N')+'.jsonl')}
  if(![IO.File]::Exists($script:owlFile) -or ([IO.FileInfo]::new($script:owlFile)).Length -lt 512KB){
    [IO.File]::AppendAllText($script:owlFile,(($row|ConvertTo-Json -Compress -Depth 4)+[Environment]::NewLine),[Text.UTF8Encoding]::new($false))
  }
 }catch{$script:owlSaveError=$true}
}
function Add-OwlSample($v){
 $a=$script:owlLast;$script:owlLast=$v
 if($null -eq $a -or $v.ts-$a.ts -gt 8000 -or $v.ts -le $a.ts){return}
 if($null -ne $a.cpu -and $null -ne $v.cpu -and [Math]::Abs($v.cpu-$a.cpu) -ge 10){
  Add-OwlRow 'cpu' ('전체 CPU {0:0.#}% → {1:0.#}%' -f $a.cpu,$v.cpu) $v.ts
 }
 if($null -ne $a.free -and $null -ne $v.free -and [Math]::Abs($v.free-$a.free) -ge 0.125){
  Add-OwlRow 'ram' ('가용 RAM {0:0.00} → {1:0.00} GiB' -f $a.free,$v.free) $v.ts
 }
}
function Sync-OwlActions{
 if(!$script:autoCpuRun){return}
 $f=Join-Path $script:autoCpuRun 'events.jsonl'
 if(![IO.File]::Exists($f)){return}
 try{
  $lines=@(Get-Content -LiteralPath $f -Encoding UTF8 -TotalCount ($script:owlSeen+250))
  for($i=$script:owlSeen;$i -lt $lines.Count;$i++){
   try{$e=$lines[$i]|ConvertFrom-Json -ErrorAction Stop}catch{break}
   $script:owlSeen++
   $message=switch($e.state){
    'applied'{"$($e.app): CPU 우선순위를 보통에서 낮음으로 잠시 조정 ($(if($e.mode -eq 'user'){'직접 요청'}else{"전체 CPU $($e.cpu)%, 해당 작업 $($e.share)%"}), 프로세스 $([Math]::Max(1,[int]$e.count))개, 최대 $($e.seconds)초)"}
    'restored'{"$($e.app): 기존 CPU 우선순위 원복 확인"}
    'candidate-selected'{"$($e.app): 조정 후보 선정 (해당 작업 $($e.share)%)"}
    {$_ -like 'skipped-*'}{"$($e.app): 실제 조정 건너뜀 ($($e.reason))"}
    'failed'{'자동 최적화 중단 · 조정 또는 원복 상태를 확인하지 못했어요.'}
    default{$null}
   }
   if($message){$when=if($e.ts){[long]$e.ts}else{[datetimeoffset]::UtcNow.ToUnixTimeMilliseconds()};$k=if($e.attempt -and $e.targetId -and $e.birth){'{0}:{1}:{2}:{3}' -f [IO.Path]::GetFileName($script:autoCpuRun),$e.attempt,$e.targetId,$e.birth}else{''}; $meta=@{app=$e.app;reason=$e.reason;key=$k};if($e.state -eq 'applied'){$meta.cpu=$e.cpu;$meta.share=$e.share};if($e.mode){$meta.mode=$e.mode;$meta.seconds=$e.seconds;$meta.count=$e.count;$meta.keys=@($e.keys)};Add-OwlRow $e.state $message $when $meta}
  }
 }catch{}
}
function Get-OwlLegacy{
 $f=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SwitchingBox\Logs\latest-session-v3.json'
 if(![IO.File]::Exists($f)){return @()}
 $info=[IO.FileInfo]::new($f)
 if($info.Length -gt 16KB -or ($info.Attributes -band [IO.FileAttributes]::ReparsePoint)){return @()}
 $card=[IO.File]::ReadAllText($f)|ConvertFrom-Json
 if($card.Schema -ne 'switching-box.run-card.v1'){return @()}
 $origin=[datetimeoffset]::Parse([string]$card.OriginUtc)
 foreach($r in ($card.Rank.Rows | Select-Object -First 5)){
  $label=switch($r.Metric){
   'cpu-spike'{'CPU {0:0.##}% → {1:0.##}%' -f $r.Before,$r.After}
   'ram-spike'{'RAM {0:0.##} → {1:0.##} MiB' -f $r.Before,$r.After}
   'cpu-avg'{'CPU 평균 {0:0.##}%' -f $r.Value}
   'ram-avg'{'RAM 평균 {0:0.##} MiB' -f $r.Value}
  }
  if($label){@{kind='legacy';text=('{0} · {1}' -f $r.Name,$label);ts=$origin.AddMilliseconds([double]$r.AtMs).ToUnixTimeMilliseconds()}}
 }
}
function Send-OwlHistory{
 if($ControlsSmoke){Send-Owl @{history=@{current=@();previous=@();legacy=@();fixture=$true}};return}
 Sync-OwlActions
 $old=@();$recent=@();$warning=''
 try{$old=@(Get-OwlLegacy)}catch{$warning='이전판 보고서 일부를 읽지 못했어요.'}
 try{
  $dir=Get-OwlReportRoot
  if([IO.Directory]::Exists($dir)){
   foreach($f in @(Get-ChildItem -LiteralPath $dir -Filter '*.jsonl' -File | Where-Object {$_.FullName -ne $script:owlFile -and $_.Length -lt 600KB -and !($_.Attributes -band [IO.FileAttributes]::ReparsePoint)} | Sort-Object LastWriteTime -Descending | Select-Object -First 5)){
    $recent+=@(Get-Content -LiteralPath $f.FullName -Encoding UTF8 -Tail 50|ForEach-Object {try{$_|ConvertFrom-Json -ErrorAction Stop}catch{}})
   }
  }
 }catch{$warning+=' 저장 이력 일부를 읽지 못했어요.'}
 if($script:owlSaveError){$warning+=' 이번 실행의 일부 기록을 저장하지 못했어요.'}
 Send-Owl @{history=@{current=@($script:owlRows.ToArray());previous=@($recent | Sort-Object ts -Descending | Select-Object -First 100);legacy=$old;warning=$warning}}
}
function Close-OwlControls{
 if($script:owlTray){$script:owlTray.Visible=$false;$script:owlTray.Dispose()}
 if($script:owlMenu){$script:owlMenu.Dispose()}
}

function Get-OwlCloseChoice([switch]$Inspect){
 $d=[Windows.Forms.Form]::new();$d.Text=(SbText '스위칭 박스 닫기');$d.Icon=$form.Icon
 $d.StartPosition='CenterParent';$d.ClientSize=[Drawing.Size]::new(490,203)
 $d.AutoScaleMode='None';$d.FormBorderStyle='FixedDialog';$d.MaximizeBox=$false;$d.MinimizeBox=$false;$d.ShowInTaskbar=$false
 $d.BackColor=[Drawing.Color]::FromArgb(19,19,25)
 $d.ForeColor=[Drawing.Color]::FromArgb(244,233,246)
 $d.Font=[Drawing.Font]::new('Malgun Gothic',10)
 function label($text,$x,$y,$color,$size,$bold){
  $l=[Windows.Forms.Label]::new();$l.Text=$text;$l.AutoSize=$true;$l.Location=[Drawing.Point]::new($x,$y)
  $l.ForeColor=$color
  if($bold){$l.Font=[Drawing.Font]::new('Malgun Gothic',$size,[Drawing.FontStyle]::Bold)}
  $d.Controls.Add($l)
 }
 $amber=[Drawing.Color]::FromArgb(255,172,114)
 $muted=[Drawing.Color]::FromArgb(190,178,201)
 $rule=[Windows.Forms.Panel]::new();$rule.BackColor=$amber;$rule.SetBounds(20,19,3,53);$d.Controls.Add($rule)
 label 'SWITCHING BOX  /  SESSION' 33 20 $amber 9 $true
 label (SbText '스위칭 박스를 어떻게 닫을까요?') 33 40 $d.ForeColor 17 $true
 $closeHint=if($NightObserve){(SbText '트레이: 실측·켜 둔 최적화 유지   ·   완전 종료: 중지')}elseif($NightPreview){(SbText '트레이: 가상 미리보기 유지   ·   완전 종료: 이 창 닫기')}else{(SbText '트레이: 실측과 최적화 유지   ·   완전 종료: 둘 다 중지')}
 label $closeHint 22 86 $muted 10 $false
 $left=20
 $buttons=@()
 foreach($item in @(@((SbText '트레이에 숨기기'),'No',161),@((SbText '완전히 종료'),'Yes',153),@((SbText '취소'),'Cancel',114))){
  $bt=[Windows.Forms.Button]::new();$bt.Text=$item[0];$bt.DialogResult=$item[1]
  $bt.UseVisualStyleBackColor=$false;$bt.FlatStyle='Flat';$bt.FlatAppearance.BorderSize=1
  $bt.FlatAppearance.BorderColor=if($item[1] -eq 'No'){$amber}else{[Drawing.Color]::FromArgb(90,77,104)}
  $bt.FlatAppearance.MouseOverBackColor=[Drawing.Color]::FromArgb(58,45,53)
  $bt.BackColor=[Drawing.Color]::FromArgb(32,29,40);$bt.ForeColor=if($item[1] -eq 'No'){$amber}else{$d.ForeColor}
  $bt.SetBounds($left,131,$item[2],46);$left+=$item[2]+10;$d.Controls.Add($bt);$buttons+=$bt
  if($item[1] -eq 'Cancel'){$d.CancelButton=$bt;$d.ActiveControl=$bt}
 }
 $s=[single]$script:uiScale;if($s -gt 1){$d.Scale([Drawing.SizeF]::new($s,$s))}
 try{
  if($Inspect){return ($buttons.Count -eq 3 -and $buttons[0].DialogResult -eq 'No' -and $buttons[1].DialogResult -eq 'Yes' -and $buttons[2].DialogResult -eq 'Cancel' -and $buttons[0].ForeColor -eq $amber -and $buttons[2].Right -lt $d.ClientSize.Width)}
  $d.ShowDialog($form)
 }finally{$d.Dispose()}
}