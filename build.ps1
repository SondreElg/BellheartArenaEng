param(
    [string]$Game = (Get-ItemPropertyValue -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1030300' -Name InstallLocation -ErrorAction SilentlyContinue),
    [switch]$Probe,
    [switch]$Install,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
if ($Probe -and $Package) { throw 'Probe builds cannot be packaged for release' }
if (!$Game) { throw 'Steam install location not found; specify the game root folder with -Game.' }
$managed = Join-Path $Game 'Hollow Knight Silksong_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
if (!(Test-Path -LiteralPath "$managed\Assembly-CSharp.dll")) { throw 'Game assemblies not found; check the -Game path.' }
if (!(Test-Path -LiteralPath "$core\BepInEx.dll")) { throw 'Install BepInEx 5 x64 in the game directory first.' }
$out = Join-Path $PSScriptRoot 'dist'
if ($Probe) { $out = Join-Path $PSScriptRoot 'test-bin' }
New-Item -ItemType Directory -Force -Path $out | Out-Null
$dll = Join-Path $out 'BellheartArena.dll'
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw '.NET SDK is required' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$libs = 'mscorlib','netstandard','System','System.Core','Assembly-CSharp','Assembly-CSharp-firstpass','Newtonsoft.Json','UnityEngine','UnityEngine.CoreModule','UnityEngine.Physics2DModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','UnityEngine.TextRenderingModule','UnityEngine.UIModule','UnityEngine.AudioModule','UnityEngine.UI','Unity.Addressables','Unity.ResourceManager','PlayMaker','UnityEngine.ScreenCaptureModule','UnityEngine.ImageConversionModule','TeamCherry.Localization','TeamCherry.SharedUtils'
$libs += 'TeamCherry.TK2D','UnityEngine.TextCoreFontEngineModule'
$refs = $libs | ForEach-Object { "/r:$managed\$_.dll" }
$files = @((Get-ChildItem "$PSScriptRoot\src\*.cs").FullName)
if ($Probe) { $files += @((Get-ChildItem "$PSScriptRoot\tests\*.cs").FullName); $refs += '/define:ARENA_PROBE' }
$art = @(Get-ChildItem "$PSScriptRoot\assets\*.png" -File | Sort-Object Name | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$art += "/resource:$PSScriptRoot\assets\bosses.json,bosses.json"
dotnet $csc /nologo /nostdlib /target:library /optimize+ /deterministic /utf8output /langversion:latest "/out:$dll" "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" "/r:$core\Mono.Cecil.dll" @refs @art @files
if ($LASTEXITCODE) { throw 'Compilation failed' }
if ($Install) {
    if (Get-Process 'Hollow Knight Silksong' -ErrorAction Ignore) { throw 'Game is running; please close it first' }
    $folder = Join-Path $Game 'BepInEx\plugins\BellheartArena'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    Copy-Item -LiteralPath $dll -Destination $folder
    if ((Get-FileHash "$folder\BellheartArena.dll").Hash -ne (Get-FileHash $dll).Hash) { throw 'Install verification failed' }
}
Get-FileHash $dll
if ($Package) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $version = [System.Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
    $path = Join-Path $out "BellheartArena-$version.zip"
    $stream = [System.IO.File]::Create($path)
    try {
        $zip = [System.IO.Compression.ZipArchive]::new($stream, 'Create')
        try {
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dll, 'BepInEx/plugins/BellheartArena/BellheartArena.dll') | Out-Null
            foreach ($doc in 'README.md','VALIDATION.md','LICENSE') {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$PSScriptRoot\$doc", $doc) | Out-Null
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Get-FileHash $path
}
