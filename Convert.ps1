# SPDX-License-Identifier: GPL-3.0-or-later
param([string]$PKHeXSource, [string]$DumpFolder, [string]$OutputFolder)
$ErrorActionPreference = 'Stop'
function CleanPath([string]$p) { return $p.Trim().Trim('"').Trim("'") }
if (!$PKHeXSource) {
    $default = Join-Path $HOME 'Downloads\PKHeX-26.10.18'
    $PKHeXSource = Read-Host "PKHeX source folder (Enter for $default)"
    if (!$PKHeXSource) { $PKHeXSource = $default }
}
$PKHeXSource = CleanPath $PKHeXSource
$core = Join-Path $PKHeXSource 'PKHeX.Core\PKHeX.Core.csproj'
if (!(Test-Path -LiteralPath $core -PathType Leaf)) { throw "PKHeX.Core.csproj not found at $core. Select the source folder, not the Compiled folder." }
$core = (Resolve-Path -LiteralPath $core).Path
$props = Join-Path $PKHeXSource 'Directory.Build.props'
if (!(Test-Path -LiteralPath $props) -or !(Select-String -LiteralPath $props -Pattern '<Version>26\.10\.18</Version>' -Quiet)) { throw 'This converter expects PKHeX source tag 26.10.18.' }
if (!$DumpFolder) {
    $DumpFolder = Read-Host "HOME dump parent folder (containing Box 001, Box 002, etc.)"
}
if (!$DumpFolder) { throw 'No dump folder entered.' }
$DumpFolder = (Resolve-Path -LiteralPath (CleanPath $DumpFolder)).Path
if (!$OutputFolder) { $OutputFolder = Join-Path (Split-Path $DumpFolder -Parent) ('PKForge-Boxes-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$OutputFolder = CleanPath $OutputFolder
$project = Join-Path $PSScriptRoot 'HomeToPKForge.csproj'
& dotnet build $project -c Release "-p:PKHeXCoreProject=$core"
if ($LASTEXITCODE -ne 0) { throw 'Build failed. Copy the error output for troubleshooting.' }
& dotnet (Join-Path $PSScriptRoot 'bin\Release\net10.0\HomeToPKForge.dll') $DumpFolder $OutputFolder
exit $LASTEXITCODE
