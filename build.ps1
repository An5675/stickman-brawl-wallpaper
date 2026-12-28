# Compila StickBrawl.exe (C# 5, .NET Framework 4.x) con il csc.exe di Windows.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$csc = Join-Path "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319" 'csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe non trovato: $csc" }
$out = Join-Path $root 'StickBrawl.exe'
$a = @('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+','/unsafe',
       '/win32icon:' + (Join-Path $root 'src\app.ico'),
       '/out:' + $out,
       '/r:' + (Join-Path $root 'lib\Microsoft.Web.WebView2.Core.dll'),
       '/r:' + (Join-Path $root 'lib\Microsoft.Web.WebView2.WinForms.dll'),
       '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $a += $_.FullName }
& $csc @a
if ($LASTEXITCODE -ne 0) { throw 'compilazione fallita' }
Copy-Item (Join-Path $root 'lib\*.dll') $root -Force
Write-Host 'StickBrawl.exe pronto'
