# Offline generator for custom UI ornaments. Requires only Windows .NET Framework and the .NET SDK used to build the project.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'test-bin'
$art = Join-Path $root 'assets'
New-Item -ItemType Directory -Force -Path $out, $art | Out-Null
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw '.NET SDK is required' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
dotnet $csc /nologo /nostdlib /optimize+ /target:exe "/out:$out\Ornaments.exe" "/r:$fx\mscorlib.dll" "/r:$fx\System.dll" "/r:$fx\System.Core.dll" "/r:$fx\System.Drawing.dll" "$PSScriptRoot\Ornaments.cs"
if ($LASTEXITCODE) { throw 'Ornament generator failed to compile' }
& "$out\Ornaments.exe" $art
if ($LASTEXITCODE) { throw 'Ornament generation failed' }
