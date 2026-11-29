# Builds TheNorns.exe with the Roslyn compiler from VS Build Tools 2022 against the .NET Framework 4.x
# assemblies shipped with Windows. No downloads.
#   .\build.ps1                 -> native\bin\TheNorns.exe
#   .\build.ps1 -Out <folder>   -> a scratch build elsewhere (native\bin stays untouched)
#   .\build.ps1 -Setup          -> also TheNorns-Setup-<version>.exe (native\setup\Setup.cs + the app's files as
#                                  an embedded zip) and a portable zip, next to the exe
#   .\build.ps1 -Out <folder> -Test "ui152: 1.5.2 UI fixes"
#                               -> a test build: the bottom band reads TEST BUILD and this text (owner, 06.11.2026)
param([string]$Out = "", [switch]$Setup, [string]$Test = "")
$ErrorActionPreference = "Stop"
if ($Test -and $Setup) { throw "-Test is for test builds: no installer or zip with a test label" }
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
# Build Tools install under Program Files (x86); the full Visual Studio 2022 (GitHub's windows runners) under Program Files
$csc = Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe", "$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $csc) { throw "Roslyn csc.exe not found (install Visual Studio Build Tools)" }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = if ($Out) { $Out } else { Join-Path $here "bin" }
New-Item -ItemType Directory -Force -Path $out | Out-Null
# the version lives in one place: AppInfo.Version / Channel (Core.cs)
$info = Get-Content (Join-Path $here "Core.cs") -Raw
$version = [regex]::Match($info, 'Version = "([^"]+)"').Groups[1].Value
$channel = [regex]::Match($info, 'Channel = "([^"]*)"').Groups[1].Value
$tag = if ($channel) { "$version-$channel" } else { $version }   # 1.0.0 / 1.1.0-beta
$refs = "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll", "System.Web.Extensions.dll", "System.Security.dll" |
    ForEach-Object { "/reference:$fw\$_" }
# every *.cs of native\ (the installer's own file is in native\setup\); icon native\TheNorns.ico;
# manifest: no elevation, per-monitor DPI
$src = Get-ChildItem $here -File | Where-Object { $_.Extension -eq ".cs" } | ForEach-Object { $_.FullName }
$common = "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/unsafe", "/langversion:7.3",
    "/win32icon:$here\TheNorns.ico", "/win32manifest:$here\app.manifest"
# the app's languages (Loc.cs): native\lang\<code>.json -> embedded as TheNorns.lang.<code>.json
$common += Get-ChildItem "$here\lang" -Filter *.json | ForEach-Object { "/resource:$($_.FullName),TheNorns.lang.$($_.BaseName).json" }
# the body's fonts (OFL) and the power display's glass texture (Body.cs)
$common += "/resource:$here\res\fonts\Orbitron.ttf,TheNorns.font.Orbitron.ttf", "/resource:$here\res\fonts\NotoSans.ttf,TheNorns.font.NotoSans.ttf", "/resource:$here\res\fonts\NotoSansSC-Regular.ttf,TheNorns.font.NotoSansSC-Regular.ttf", "/resource:$here\res\fonts\NotoSansSC-Bold.ttf,TheNorns.font.NotoSansSC-Bold.ttf",
    "/resource:$here\res\power_glass.png,TheNorns.power_glass.png", "/resource:$here\res\glass_smudge.png,TheNorns.glass_smudge.png","/resource:$here\res\spawn_alert.wav,TheNorns.spawn_alert.wav", "/resource:$here\res\spawn_faction_toggle.wav,TheNorns.spawn_faction_toggle.wav", "/resource:$here\res\rewarp_breaker.wav,TheNorns.rewarp_breaker.wav", "/resource:$here\res\name_path.txt,TheNorns.name_path.txt", "/resource:$root\CHANGELOG.md,TheNorns.CHANGELOG.md", "/resource:$here\res\pvp_db.json,TheNorns.pvp_db.json", "/resource:$here\res\pvp_demo.log,TheNorns.pvp_demo.log", "/resource:$here\res\pvp_demo2.log,TheNorns.pvp_demo2.log", "/resource:$here\res\pvp_demo3.log,TheNorns.pvp_demo3.log", "/resource:$here\res\pvp_demo4.log,TheNorns.pvp_demo4.log", "/resource:$here\res\pvp_demo5.log,TheNorns.pvp_demo5.log", "/resource:$here\res\pvp_demo6.log,TheNorns.pvp_demo6.log"
# a test build's label, embedded as TheNorns.testbuild.txt (Body.cs PaintBand); a release build has none
$testRes = @()
if ($Test) {
    $testFile = Join-Path ([IO.Path]::GetTempPath()) ("norns_test_" + [guid]::NewGuid().ToString("N").Substring(0, 8) + ".txt")
    [IO.File]::WriteAllText($testFile, $Test, (New-Object System.Text.UTF8Encoding $false))
    $testRes = @("/resource:$testFile,TheNorns.testbuild.txt")
}
& $csc @common @testRes "/out:$out\TheNorns.exe" "/main:TheNorns.Program" @refs @src
if ($Test) { Remove-Item -Force $testFile }
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Get-Item "$out\TheNorns.exe" | Select-Object FullName, Length, LastWriteTime

if ($Setup) {
    # what gets installed: the exe, the license, readme and changelog (those that exist)
    $stage = Join-Path ([IO.Path]::GetTempPath()) ("norns_stage_" + [guid]::NewGuid().ToString("N").Substring(0, 8))
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    Copy-Item "$out\TheNorns.exe" $stage
    if (-not (Test-Path "$root\LICENSE")) { throw "missing LICENSE in $root" }
    foreach ($f in "LICENSE", "README.md", "CHANGELOG.md") { if (Test-Path "$root\$f") { Copy-Item "$root\$f" $stage } }
    # third-party licenses of what the exe embeds: the fonts (OFL) and the loadersz animation (MIT)
    New-Item -ItemType Directory -Force -Path "$stage\licenses" | Out-Null
    Copy-Item "$here\res\fonts\*-OFL.txt", "$here\res\loadersz-LICENSE.txt" "$stage\licenses"
    $payload = Join-Path $stage "..\$(Split-Path $stage -Leaf).zip"
    # zip with "/" in entry names (Compress-Archive of Windows PowerShell 5 writes "\")
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    if (Test-Path $payload) { Remove-Item -Force $payload }
    $zip = [System.IO.Compression.ZipFile]::Open($payload, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        Get-ChildItem $stage -Recurse -File | ForEach-Object {
            $name = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $name, [System.IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $refsSetup = $refs + "/reference:$fw\System.IO.Compression.dll", "/reference:$fw\System.IO.Compression.FileSystem.dll"
    $setupExe = Join-Path $out "TheNorns-Setup-$tag.exe"
    & $csc @common "/out:$setupExe" "/main:TheNorns.SetupProgram" "/resource:$payload,TheNorns.payload.zip" @refsSetup @src "$here\setup\Setup.cs"
    if ($LASTEXITCODE -ne 0) { throw "setup build failed" }
    # portable zip: the same files, unpack and run
    $portable = Join-Path $out "TheNorns-$tag-portable.zip"
    Copy-Item -Force $payload $portable
    Remove-Item -Recurse -Force $stage, $payload
    Get-Item $setupExe, $portable | Select-Object FullName, Length, LastWriteTime
    Get-FileHash $setupExe, $portable -Algorithm SHA256 | Select-Object Hash, Path
}
