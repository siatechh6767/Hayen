# Builds dist\Hayen.exe. Needs nothing beyond Windows 10/11 (uses the compiler that ships with .NET Framework).
#   .\build.ps1          build the app
#   .\build.ps1 -Test    also run the tests (simulated devices only)
#   .\build.ps1 -Assets  redraw the pictures first
param([switch]$Test, [switch]$Assets)
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $csc = "$net\csc.exe"
New-Item -ItemType Directory -Force dist, build | Out-Null
if ($Assets) { & $csc /nologo /out:build\MakeAssets.exe /r:System.Drawing.dll tools\MakeAssets.cs; if ($LASTEXITCODE) { exit 1 }; & build\MakeAssets.exe assets }
$res = 'LiquidGlass.ps','dark0.jpg','dark1.jpg','dark2.jpg','light0.jpg','light1.jpg','light2.jpg','dark3.jpg','light3.jpg','lang-ja.txt','lang-zh.txt','lang-es.txt','lang-de.txt','lang-fr.txt','lang-pt.txt','qk61.json','qk61v2.json','Hayen.ico' | ForEach-Object { "/resource:assets\$_,$_" }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /utf8output /codepage:65001 /out:dist\Hayen.exe /win32icon:assets\Hayen.ico /win32manifest:src\app.manifest "/lib:$net\WPF" `
  /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $res (Get-ChildItem src\*.cs, src\makers\*.cs, src\halls\*.cs).FullName
if ($LASTEXITCODE) { exit 1 }
if ($Test) {
  $core = 'Hid','Protocol','Shark','Logitech','Core','Catalog','Brands','Lang','Board','Fgg','Keychron','Deer','Sims','Atk','Razer','Makers','Halls','Update','Power','Options','AutoStart','Shapes' | ForEach-Object { "src\$_.cs" }; $core += (Get-ChildItem src\makers\*.cs, tools\makers\*.cs, src\halls\*.cs, tools\halls\*.cs).FullName
  & $csc /nologo /utf8output /codepage:65001 /out:build\Tests.exe /r:System.Web.Extensions.dll tools\Tests.cs tools\BoardTests.cs tools\AtkTests.cs tools\MakerTests.cs tools\HallTests.cs tools\UpdateTests.cs tools\PowerTests.cs tools\ExtraTests.cs tools\LogiExtraTests.cs tools\AutoStartTests.cs tools\ShapeTests.cs tools\TestResources.cs $core; if ($LASTEXITCODE) { exit 1 }; & build\Tests.exe; if ($LASTEXITCODE) { exit 1 }
}
Get-Item dist\Hayen.exe | Select-Object Name, Length
