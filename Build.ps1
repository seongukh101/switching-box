# 소스와 외부 구성 요소로 설치 파일을 만듭니다. 설치하거나 Windows 설정을 바꾸지 않습니다.
# -Vendor: vendor.sha256에 적힌 파일을 같은 경로로 넣어 둔 폴더
param([Parameter(Mandatory)][string]$Vendor,[Parameter(Mandatory)][string]$Out)
$ErrorActionPreference='Stop'
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe";$src=Join-Path $PSScriptRoot 'src'
$Vendor=(Resolve-Path -LiteralPath $Vendor).ProviderPath
if(Test-Path -LiteralPath $Out){throw '결과 폴더가 이미 있어요. 새 폴더를 정해 주세요.'}
$Out=[IO.Directory]::CreateDirectory([IO.Path]::Combine((Get-Location).ProviderPath,$Out)).FullName
$p="$Out\payload";[void][IO.Directory]::CreateDirectory("$p\SensorSetup")
foreach($line in [IO.File]::ReadAllLines("$PSScriptRoot\vendor.sha256")){
 $hash,$name=$line -split '  ',2;$from=Join-Path $Vendor $name.Replace('/','\')
 if(!(Test-Path -LiteralPath $from) -or (Get-FileHash -LiteralPath $from).Hash -ne $hash){throw "외부 구성 요소가 없거나 달라요: $name"}
 $to=Join-Path $p $name.Replace('/','\');[void][IO.Directory]::CreateDirectory((Split-Path $to));Copy-Item -LiteralPath $from $to
}
function Invoke-Csc([string[]]$a){& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 @a;if($LASTEXITCODE){throw '컴파일하지 못했어요.'}}
Get-ChildItem "$src\app" -File|Where-Object{$_.Name -notin 'OwlRestoreGuard.cs','OwlDashboard.Launcher.cs'}|Copy-Item -Destination $p
Copy-Item "$src\sensor\*" "$p\SensorSetup" -Exclude 'Owl.SensorHost.cs'
$icon="/win32icon:$src\app\Owl.ico"
Invoke-Csc $icon,'/r:System.Windows.Forms.dll',"/out:$p\OwlDashboard.Launcher.exe","$src\app\OwlDashboard.Launcher.cs"
Invoke-Csc $icon,"/out:$p\OwlRestoreGuard.exe","$src\app\OwlRestoreGuard.cs","$src\app\SbYield.cs"
Invoke-Csc "/r:$([psobject].Assembly.Location)","/out:$p\SensorSetup\Owl.SensorHost.exe","$src\sensor\Owl.SensorHost.cs"
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$zip="$Out\SwitchingBox.App.zip";$z=[IO.Compression.ZipFile]::Open($zip,'Create')
try{foreach($f in Get-ChildItem $p -Recurse -File){[void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$f.FullName,$f.FullName.Substring($p.Length+1).Replace('\','/'),'Optimal')}}finally{$z.Dispose()}
$i="$src\installer";$forms='/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:Microsoft.CSharp.dll'
Invoke-Csc ($forms+@($icon,"/win32manifest:$i\SwitchingBoxSetup.manifest","/resource:$zip,SwitchingBox.App.zip","/resource:$i\SensorRemoval.ps1,SensorRemoval.ps1",'/r:System.IO.Compression.dll',"/out:$Out\SwitchingBoxSetup.exe","$i\SwitchingBoxSetup.cs"))
Invoke-Csc ($forms+@($icon,"/win32manifest:$src\check\SwitchingBoxCheck.manifest",'/r:System.Web.Extensions.dll',"/out:$Out\SwitchingBoxCheck.exe","$src\check\SwitchingBoxCheck.cs"))
Get-ChildItem $Out -Filter *.exe|Get-FileHash|Select-Object Hash,@{n='File';e={Split-Path $_.Path -Leaf}}
