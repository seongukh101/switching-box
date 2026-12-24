param([Parameter(Mandatory)][string]$Root,[ValidateSet('ko','en')][string]$Language)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$src=Join-Path $Root 'RC-Build\payload';$sdk=Join-Path $Root 'RC-Build\payload\WebView2'
foreach($n in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'){Add-Type -Path (Join-Path $sdk $n)}
$loader=Join-Path $sdk 'runtimes\win-x64\native';$env:PATH=$loader+';'+$env:PATH
$out=Join-Path $Root 'Localization-QA';[void][IO.Directory]::CreateDirectory($out)
function Await($task){
 $stop=[datetime]::UtcNow.AddSeconds(25)
 while(!$task.IsCompleted -and [datetime]::UtcNow -lt $stop){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 40}
 if(!$task.IsCompleted){throw 'Timed out'}
 if($task.IsFaulted){throw $task.Exception.GetBaseException()}
 return $task.GetAwaiter().GetResult()
}
function Pump([int]$ms){$end=[datetime]::UtcNow.AddMilliseconds($ms);while([datetime]::UtcNow -lt $end){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 30}}
$form=[Windows.Forms.Form]::new();$form.Text="Switching Box v25 $Language · synthetic preview";$form.ClientSize=[Drawing.Size]::new(1240,800);$form.StartPosition='Manual';$form.Location=[Drawing.Point]::new(-12000,-12000);$form.ShowInTaskbar=$false
$view=[Microsoft.Web.WebView2.WinForms.WebView2]::new();$view.Dock='Fill';$view.CreationProperties=[Microsoft.Web.WebView2.WinForms.CoreWebView2CreationProperties]::new();$view.CreationProperties.UserDataFolder=Join-Path $out ("WebView-"+$Language);$form.Controls.Add($view)
try{
 $form.Show();$null=Await ($view.EnsureCoreWebView2Async())
 $core=$view.CoreWebView2
 $core.Settings.IsWebMessageEnabled=$true
 $core.Settings.AreHostObjectsAllowed=$false
 $core.Settings.AreDefaultContextMenusEnabled=$false
 $core.SetVirtualHostNameToFolderMapping('sb-l10n-qa.invalid',$src,[Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind]::Deny)
 $page=if($Language -eq 'en'){'Dashboard.en.html'}else{'Dashboard.html'}
 $url='https://sb-l10n-qa.invalid/'+$page+'?langPref='+$Language
 $script:loaded=$false;$script:navOk=$false
 $core.Add_NavigationStarting({param($o,$e) if($e.Uri -notin @('about:blank',$url)){$e.Cancel=$true}})
 $core.Add_NewWindowRequested({param($o,$e)$e.Handled=$true})
 $core.Add_NavigationCompleted({param($o,$e)$script:loaded=$true;$script:navOk=$e.IsSuccess})
 # The QA host records messages but never handles optimization, startup, or external commands.
 $script:messages=[Collections.Generic.List[string]]::new()
 $core.Add_WebMessageReceived({param($o,$e)try{$script:messages.Add($e.TryGetWebMessageAsString())}catch{}})
 $core.Navigate($url)
 $until=[datetime]::UtcNow.AddSeconds(20)
 while(!$script:loaded -and [datetime]::UtcNow -lt $until){Pump 100}
 if(!$script:navOk){throw 'Navigation failed'}
 $seed=@'
(()=>{
 if(!window.sbQa) return {error:"sbQa missing"};
 window.sbQa.enterLive();
 const now=Date.now();
 window.sbQa.receive({nightOptState:"on"});
 for(let i=0;i<60;i++){
  const ts=now-177000+i*3000,cpu=i===52?96:Math.round(43+10*Math.sin(i/6));
  window.sbQa.receive({token:1,ts,cpu,ram:86,ssd:16,free:2.2,total:15.7,commit:82,temp:63,clockMHz:2900,cpuModel:"Example CPU",installedRam:17179869184,systemDisk:1e12,drive:"C:"});
 }
 window.sbQa.receive({autoObserve:{state:"applied",ts:now-4000,app:"Archive Utility",reason:"high-load",mode:"auto",seconds:6,count:1}});
 window.sbQa.receive({autoObserve:{state:"restored",ts:now-1000,app:"Archive Utility",reason:"lease-ended",mode:"auto"}});
 return {lang:document.documentElement.lang,samples:window.sbQa.state().samples};
})()
'@
 $initial=(Await ($core.ExecuteScriptAsync($seed))) | ConvertFrom-Json
 if($initial.lang -ne $Language -or $initial.samples -lt 50){throw "Fixture failed: $($initial|ConvertTo-Json -Compress)"}
 $now=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
 $mock=@{state='ok';cpu=@('Example CPU');memory=@{types=@('LPDDR5');installed=16;max=32};gpus=@(@{name='Example Graphics';count=1});updates=@{read=$true;restart=$false;build='26100.1234';items=@(@{kb='KB1234567';date='2026-12-23'})}}
 $core.PostWebMessageAsJson((@{pcSummary=$mock;nightStartup=@{enabled=$false;blocked=$false;message=if($Language -eq 'en'){'Off by default'}else{'기본 꺼짐'}}}|ConvertTo-Json -Compress -Depth 8))
 Pump 600
 function Capture([string]$name){$st=[IO.File]::Open((Join-Path $out ($Language+'-'+$name+'.png')),[IO.FileMode]::Create);try{$null=Await ($core.CapturePreviewAsync([Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat]::Png,$st))}finally{$st.Dispose()}}
 $homeResult=(Await ($core.ExecuteScriptAsync(@'
(()=>{const q=id=>document.getElementById(id);return {title:document.title,status:q("status").innerText,button:q("sbOpenDash").innerText,selected:q("sbLanguage").value,scroll:document.documentElement.scrollWidth,width:innerWidth,buttons:Array.from(document.querySelectorAll(".acts .btn")).every(b=>b.scrollWidth<=b.clientWidth+2),text:q("sbHome").innerText}})()
'@)))|ConvertFrom-Json
 Capture 'home'
 $null=Await ($core.ExecuteScriptAsync('document.getElementById("sbOpenDash").click();true'))
 $r0=@(@{pid=10;birth='10';app='Archive Utility';mem=432013312;priority='Normal';cpuMs=100},@{pid=11;birth='11';app='Document Editor';mem=4509925376;priority='Normal';cpuMs=200})
 $r1=@(@{pid=10;birth='10';app='Archive Utility';mem=432013312;priority='Normal';cpuMs=2500},@{pid=11;birth='11';app='Document Editor';mem=4509925376;priority='Normal';cpuMs=400})
 foreach($frame in @(@{ts=$now-3000;front=11;cores=8;rows=$r0},@{ts=$now;front=11;cores=8;rows=$r1})){$core.PostWebMessageAsJson((@{processOverview=$frame;processActions=@()}|ConvertTo-Json -Compress -Depth 7));Pump 200}
 $core.PostWebMessageAsJson((@{pcSummary=$mock}|ConvertTo-Json -Compress -Depth 7));Pump 600
 $dash=(Await ($core.ExecuteScriptAsync(@'
(()=>{const q=id=>document.getElementById(id);return {title:q("sbRTitle").innerText,back:q("sbBackHome").innerText,visible:!q("sbR7").hidden,rows:q("sbProcessRows").innerText,updates:q("sbWinUpdatesNote").innerText,scroll:document.documentElement.scrollWidth,width:innerWidth,text:q("sbR7").innerText}})()
'@)))|ConvertFrom-Json
 Capture 'dashboard'
 $null=Await ($core.ExecuteScriptAsync('document.getElementById("sbBackHome").click();true'))
 $back=(Await ($core.ExecuteScriptAsync('!document.getElementById("sbHome").hidden')))|ConvertFrom-Json
 if(!$dash.visible -or !$back -or $homeResult.scroll -gt $homeResult.width+2 -or $dash.scroll -gt $dash.width+2 -or !$homeResult.buttons -or $homeResult.selected -ne $Language -or $dash.rows -notmatch 'Archive Utility'){throw 'UI verification failed'}
 if($Language -eq 'en' -and ($homeResult.text+$dash.text) -match '[\uAC00-\uD7A3]'){throw 'Unexpected untranslated visible screen content'}
 $result=@{language=$Language;fixture=$true;commandsHandled=0;sampleCount=$initial.samples;home=$homeResult;dashboard=$dash;back=$back;messages=@($script:messages)}
 $result|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $out ($Language+'-result.json')) -Encoding UTF8
 $summary=@{language=$Language;samples=$initial.samples;title=$homeResult.title;status=$homeResult.status;dashboard=$dash.title;back=$back;buttons=$homeResult.buttons;noOverflow=$true;noHostMutations=$true}
 $summary|ConvertTo-Json -Compress
}finally{$view.Dispose();$form.Dispose()}
