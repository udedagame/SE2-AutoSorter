# Builds Release, runs the rule tests and zips a package a player can run without building anything
# (Keen's SE2 Prototype Skill template, plus AutoSorter's docs and settings):
#   AutoSorter.dll, 0Harmony.dll, launch.cmd (double-click), launch.ps1, find-game.ps1, AutoSorter.json,
#   README (EN + RU), CHANGELOG, licences, built-for.txt (the game build it was compiled against)
# Output: dist\AutoSorter_v<version>.zip   (version from SE2AutoSorter.csproj unless -Version is given)
param([string]$Version, [string]$Dotnet = "dotnet")
$ErrorActionPreference = "Stop"
$repo = $PSScriptRoot
$name = "AutoSorter"
if (-not $Version) {
    $Version = @(([xml](Get-Content (Join-Path $repo "SE2AutoSorter.csproj") -Raw)).Project.PropertyGroup.Version | Where-Object { $_ })[0]
}

& $Dotnet build (Join-Path $repo "SE2AutoSorter.csproj") -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Release build failed" }
& $Dotnet run --project (Join-Path $repo "tests\AutoSorter.Tests.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

$dist = Join-Path $repo "dist"
$stage = Join-Path $dist "stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

Copy-Item (Join-Path $repo "bin\Release\$name.dll") $stage
Copy-Item (Join-Path $repo "bin\Release\0Harmony.dll") $stage
Copy-Item (Join-Path $repo "tools\launch.cmd") $stage
Copy-Item (Join-Path $repo "tools\launch.ps1") $stage
Copy-Item (Join-Path $repo "tools\find-game.ps1") $stage
foreach ($doc in @("AutoSorter.json", "README.md", "README-RU.md", "DESCRIPTION-EN.md", "RELEASE-NOTES.md", "CHANGELOG.md", "VALIDATION.md", "LICENSE", "LICENSE-BuildPlanner.txt", "THIRD-PARTY-NOTICES.txt")) {
    Copy-Item (Join-Path $repo $doc) $stage
}
# Harmony is MIT: its licence text must travel with 0Harmony.dll.
$harmonyLicense = Join-Path $repo "tools\0Harmony-LICENSE.txt"
if (-not (Test-Path $harmonyLicense)) { throw "tools\0Harmony-LICENSE.txt is missing; it must ship with 0Harmony.dll." }
Copy-Item $harmonyLicense $stage

# The game build the DLL was compiled against (this machine's Game2Dir), for the launcher.
$props = Join-Path $repo "Game2Dir.local.props"
if (Test-Path $props) {
    $game2 = ([xml](Get-Content $props -Raw)).Project.PropertyGroup.Game2Dir
    $sim = Join-Path $game2 "Game2.Simulation.dll"
    if (Test-Path $sim) {
        $built = (Get-Item $sim).VersionInfo.FileVersion
        Set-Content (Join-Path $stage "built-for.txt") $built -Encoding ascii
        Write-Host "AutoSorter $Version built for game $built"
    }
}

$zip = Join-Path $dist "${name}_v$Version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Zip with forward-slash entry names inside an AutoSorter\ folder.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stageFull = (Get-Item $stage).FullName
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in Get-ChildItem $stageFull -Recurse -File) {
        $entry = "AutoSorter/" + $f.FullName.Substring($stageFull.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $entry) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Package created: $zip"
