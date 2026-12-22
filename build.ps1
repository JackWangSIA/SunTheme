#requires -Version 5.1
<#
    Build SunTheme.exe with the C# compiler that ships with .NET Framework 4.x.
    No SDK, NuGet package, or administrator rights are needed.
    Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe from .NET Framework 4.x was not found: $csc" }

$out = Join-Path $root 'SunTheme.exe'
$manifest = Join-Path $root 'src\SunTheme.manifest'
$icon = Join-Path $root 'assets\SunTheme.ico'
$runner = Join-Path $root 'src\RunnerScript.ps1'
$sources = Get-ChildItem -Path (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $sources) { throw 'No C# source files found in src.' }
if (-not (Test-Path $runner)) { throw 'src\RunnerScript.ps1 is missing.' }

$compilerArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/debug-', '/codepage:65001',
    "/out:$out", "/win32icon:$icon", "/win32manifest:$manifest",
    "/resource:$runner,SunTheme.RunnerScript.ps1",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll', '/r:Microsoft.CSharp.dll'
) + $sources

Write-Host 'Compiling SunTheme.exe ...'
& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (csc exit code $LASTEXITCODE)." }

$file = Get-Item $out
Write-Host ("Built {0} ({1:N0} bytes)" -f $file.FullName, $file.Length)
Get-FileHash -Algorithm SHA256 -Path $out | Select-Object Algorithm, Hash
