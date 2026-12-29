#requires -Version 7
<#
.SYNOPSIS
    Tests and builds the HomeLens plugin and writes ../artifacts/swing-trade-homelens.zip.
.DESCRIPTION
    Until the HomeLens packages are published, the plugin contract is packed and the widget SDK copied from a HomeLens
    clone into git-ignored folders here. The clone is only read.
#>
param(
    [string]$HomeLensRepo = $env:HOMELENS_REPO,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

if (-not $HomeLensRepo) {
    $main = Split-Path (git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir)
    $HomeLensRepo = Join-Path $main '../../homelens/homelens'
}
if (-not (Test-Path (Join-Path $HomeLensRepo 'web/sdk/package.json'))) {
    throw "No HomeLens clone at $HomeLensRepo. Pass -HomeLensRepo or set HOMELENS_REPO."
}
$HomeLensRepo = (Resolve-Path $HomeLensRepo).Path

function Reset-Folder($path) {
    if (Test-Path $path) { Remove-Item $path -Recurse -Force }
    New-Item -ItemType Directory -Path $path | Out-Null
}

# The contract, packed from a copy so that the clone gets no bin or obj.
$packages = Join-Path $PSScriptRoot '.packages'
Reset-Folder $packages
$source = Join-Path $packages 'source'
New-Item -ItemType Directory -Path "$source/src", "$packages/feed" | Out-Null
Copy-Item "$HomeLensRepo/Directory.Build.props", "$HomeLensRepo/Directory.Packages.props" $source
$contract = 'Spydersoft.HomeLens.Plugins.Abstractions'
Copy-Item "$HomeLensRepo/src/$contract" "$source/src" -Recurse
Remove-Item "$source/src/$contract/bin", "$source/src/$contract/obj" -Recurse -Force -ErrorAction SilentlyContinue
# A new version per build, so NuGet's cache never serves an older contract.
$version = "0.0.0-local.$(Get-Date -Format yyyyMMddHHmmss)"
Set-Content "$packages/version.props" "<Project><PropertyGroup><HomeLensAbstractionsVersion>$version</HomeLensAbstractionsVersion></PropertyGroup></Project>"

# The widget SDK, as source.
$sdk = Join-Path $PSScriptRoot 'web/.sdk'
Reset-Folder $sdk
Copy-Item "$HomeLensRepo/web/sdk/package.json", "$HomeLensRepo/web/sdk/federation.mjs" $sdk
Copy-Item "$HomeLensRepo/web/sdk/src" $sdk -Recurse

Push-Location $PSScriptRoot
try {
    dotnet pack "$source/src/$contract" -c Release -p:Version=$version -o "$packages/feed"
    if (-not $SkipTests) {
        dotnet test --project tests
    }
    $publish = Join-Path $packages 'publish'
    dotnet publish server -c Release -o $publish

    Push-Location web
    try {
        corepack yarn install
        if (-not $SkipTests) { corepack yarn test }
        corepack yarn build
    }
    finally { Pop-Location }

    $stage = Join-Path $packages 'stage'
    New-Item -ItemType Directory -Path "$stage/server" | Out-Null
    Copy-Item plugin.json $stage
    Copy-Item "$publish/*.dll", "$publish/*.deps.json" "$stage/server"
    Copy-Item web/dist "$stage/web" -Recurse

    $artifacts = Join-Path $PSScriptRoot '../artifacts'
    New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
    $zip = Join-Path (Resolve-Path $artifacts) 'swing-trade-homelens.zip'
    if (Test-Path $zip) { Remove-Item $zip }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
    Write-Host "Built $zip"
}
finally { Pop-Location }
