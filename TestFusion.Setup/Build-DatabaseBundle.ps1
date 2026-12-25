#Requires -Version 5.1

[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',
    [string]$OutputPath = (Join-Path $PSScriptRoot 'publish\TestFusion.DatabaseMigrations.exe')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force | Out-Null
$previousConfiguration = $env:TESTFUSION_MIGRATION_CONFIGURATION

Push-Location $root
try {
    Remove-Item Env:TESTFUSION_MIGRATION_CONFIGURATION -ErrorAction SilentlyContinue
    dotnet ef migrations bundle --project TestFusion.Data --startup-project TestFusion.Web --context AppDbContext --configuration Release --self-contained --target-runtime $Runtime --output $OutputPath --force
    if ($LASTEXITCODE -ne 0) { throw 'Could not build the TestFusion migration bundle.' }
} finally {
    $env:TESTFUSION_MIGRATION_CONFIGURATION = $previousConfiguration
    Pop-Location
}
