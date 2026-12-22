#Requires -Version 7.3
[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version = '0.1.2',
    [string] $DotNet = 'dotnet',
    [string] $OutputDir = (Join-Path $PSScriptRoot '../../dist/installer')
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = (New-Item -ItemType Directory -Force -Path $OutputDir).FullName
$publish = Join-Path $output 'publish'
$msi = Join-Path $output "MPAD-Setup-$Version-win-x64.msi"
$setup = Join-Path $output "MPAD-Setup-$Version-win-x64.exe"
$wixVersion = '5.0.2'
$toolDir = Join-Path $output 'tools'
$wix = Join-Path $toolDir 'wix.exe'

Push-Location $repo
try {
    & $DotNet publish Windows/MPAD.csproj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=none "-p:Version=$Version" -o $publish

    if (!(Test-Path -LiteralPath $wix)) {
        & $DotNet tool install wix --version $wixVersion --tool-path $toolDir
    }

    # Keep the WiX extension cache with the build instead of modifying global tools.
    Push-Location $output
    try {
        $extension = Join-Path $output ".wix/extensions/WixToolset.Bal.wixext/$wixVersion/wixext5/WixToolset.BootstrapperApplications.wixext.dll"
        if (!(Test-Path -LiteralPath $extension)) {
            & $wix extension add "WixToolset.Bal.wixext/$wixVersion"
        }
        if (!(Test-Path -LiteralPath $extension)) { throw "Extension WiX introuvable : $extension" }
    } finally { Pop-Location }

    & $wix build -arch x64 -d "Version=$Version" -d "PublishDir=$publish" `
        -o $msi Windows/Installer/MPAD.wxs
    & $wix build -arch x64 -ext $extension -culture fr-FR -d "Version=$Version" `
        -d "MsiPath=$msi" -o $setup Windows/Installer/Setup.wxs
    Get-Item -LiteralPath $setup
} finally { Pop-Location }
