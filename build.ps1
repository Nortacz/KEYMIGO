# Builds KEYMIGO.exe with the compiler that is already part of Windows, runs its self-check and makes the installer from it.
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $PSScriptRoot 'KEYMIGO.exe'
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','Microsoft.CSharp.dll','System.Xaml.dll',
        'WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$out" "/res:$PSScriptRoot\src\Window.xaml,Window.xaml" "/res:$PSScriptRoot\src\Setup.xaml,Setup.xaml" (0..3 | ForEach-Object { "/res:$PSScriptRoot\src\logo$_.ico,logo$_.ico" }) (Get-ChildItem "$PSScriptRoot\src\zvuky\*.mp3" | ForEach-Object { "/res:$($_.FullName),$($_.Name)" }) "/win32icon:$PSScriptRoot\src\logo2.ico" $refs "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE) { exit 1 }
$log = [IO.Path]::GetTempFileName()
$p = Start-Process $out '--test' -Wait -PassThru -RedirectStandardOutput $log
Get-Content $log; Remove-Item $log
if ($p.ExitCode) { exit $p.ExitCode }
New-Item -ItemType Directory -Force "$PSScriptRoot\instalacka" | Out-Null
Copy-Item $out "$PSScriptRoot\instalacka\KEYMIGO-Setup.exe" -Force
"Instalacka: $PSScriptRoot\instalacka\KEYMIGO-Setup.exe, verze $((Get-Item $out).VersionInfo.FileVersion)"
