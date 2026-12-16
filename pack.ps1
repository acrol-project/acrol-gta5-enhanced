# Makes the zip for players in artifacts\.
# Needs acrol-core next to this repository, and the .NET SDK.
# To sign the programs in between: -Step Files, sign what is in artifacts\ACROL, then -Step Zip.
param(
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+$')] [string] $Version,
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+$')] [string] $CoreVersion,
    [ValidateSet('All', 'Files', 'Zip')] [string] $Step = 'All'
)
$ErrorActionPreference = 'Stop'
$core = Join-Path $PSScriptRoot '..\acrol-core'
$out = Join-Path $PSScriptRoot 'artifacts'
$files = Join-Path $out 'ACROL'

if ($Step -ne 'Zip') {
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    New-Item -ItemType Directory $files | Out-Null

    function Invoke-Checked([string] $Program, [string[]] $Arguments) {
        & $Program @Arguments | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "$Program $($Arguments -join ' ') failed." }
    }

    # No debug files, and no folder names of the machine that builds. One product name and version on all our files.
    $common = '-c', 'Release', '-o', $files, '-p:DebugType=none', '-p:ContinuousIntegrationBuild=true', '-p:IncludeSourceRevisionInInformationalVersion=false', '-p:Product=ACROL', "-p:InformationalVersion=$Version"
    Invoke-Checked dotnet (@('publish', (Join-Path $core 'src\Acrol.Cli'), "-p:Version=$CoreVersion") + $common)
    Invoke-Checked dotnet (@('publish', (Join-Path $PSScriptRoot 'src\Acrol.Gta5.Cli'), "-p:Version=$Version") + $common)

    # The licences ask for their text to travel with the programs.
    $packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
    Copy-Item (Join-Path $PSScriptRoot 'LICENSE') (Join-Path $files 'LICENSE.txt')
    Copy-Item (Join-Path $PSScriptRoot 'THIRD_PARTY_NOTICES.md') $files
    $licences = New-Item -ItemType Directory (Join-Path $files 'licenses')
    Copy-Item (Join-Path $packages 'nvorbis\0.10.5\LICENSE') (Join-Path $licences 'NVorbis.txt')
    Copy-Item (Join-Path $packages 'newtonsoft.json\13.0.3\LICENSE.md') (Join-Path $licences 'Newtonsoft.Json.txt')
    @"
ACROL for GTA V Enhanced $Version

STORY MODE ONLY. Never start GTA Online with mods installed.

ACROL is a command-line program: it does nothing when you double-click it.
Follow the install guide:
https://github.com/acrol-project/acrol-gta5-enhanced/blob/main/docs/install.md

Make your own station:
https://github.com/acrol-project/acrol-core/blob/main/docs/make-a-station.md
"@ | Set-Content (Join-Path $files 'README.txt') -Encoding ascii
}
if ($Step -eq 'Files') { return }

Compress-Archive $files (Join-Path $out "ACROL-GTA5-Enhanced-$Version.zip")

Remove-Item $files -Recurse -Force
Get-ChildItem $out | Select-Object Name, Length, @{ n = 'SHA256'; e = { (Get-FileHash $_.FullName).Hash } } | Format-List | Out-Host
