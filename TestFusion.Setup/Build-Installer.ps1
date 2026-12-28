#Requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PostgresDirectory,
    [Parameter(Mandatory = $true)]
    [string]$VcRedistPath,
    [Parameter(Mandatory = $true)]
    [string]$EdgeInstallerPath,
    [string]$Version,
    [string]$InnoCompiler
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Build the installer on 64-bit Windows with the .NET MAUI Windows workload.'
}
$root = Split-Path -Parent $PSScriptRoot
if (-not $Version) {
    $project = [xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)
    $prefix = [string]$project.Project.PropertyGroup.VersionPrefix
    $suffix = [string]$project.Project.PropertyGroup.VersionSuffix
    $Version = if ($suffix) { "$prefix-$suffix" } else { $prefix }
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9][A-Za-z0-9.-]*)?$') {
    throw 'The release version must use a three-part version number and an optional prerelease suffix.'
}
$publish = Join-Path $PSScriptRoot 'publish'
$stage = Join-Path $publish ('build-' + [Guid]::NewGuid().ToString('N'))
$payload = Join-Path $stage 'payload'
$output = Join-Path $stage 'output'
$numericVersion = $Version.Split('-')[0]
$runtime = 'win-x64'

function Invoke-CheckedCommand {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $File) failed (exit code $LASTEXITCODE)." }
}

function Assert-MicrosoftPackage {
    param([string]$Path, [string]$Extension)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf) -or [IO.Path]::GetExtension($Path) -ne $Extension) {
        throw "Expected a $Extension prerequisite package."
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
        throw "The Microsoft prerequisite package failed signature verification: $(Split-Path -Leaf $Path)"
    }
}

function Assert-ReleaseSettings {
    foreach ($project in @('TestFusion.Maui', 'TestFusion.Worker', 'TestFusion.Web')) {
        $path = Join-Path $root "$project\appsettings.json"
        $settings = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
        $expected = 'Host=localhost;Port=5432;Database=testfusion;Username=testfusion;Password=CHANGE_ME'
        if ($settings.ConnectionStrings.PostGresConnection -and $settings.ConnectionStrings.PostGresConnection -cne $expected) {
            throw "$project appsettings.json contains a non-placeholder connection string. Use the clean release configuration."
        }
        if ($settings.AuthSettings.Email -or $settings.AuthSettings.Password -or
            $settings.SiteSettings.SessionPath -or $settings.StorageSettings.DataProtectionKeysPath -or $settings.StorageSettings.LogDirectory) {
            throw "$project appsettings.json contains local credentials or storage paths. Use the clean release configuration."
        }
    }
}

function Assert-PublishOutput {
    param([string]$Directory, [string]$Executable, [switch]$Desktop)
    foreach ($file in @($Executable, 'coreclr.dll', 'hostfxr.dll', 'hostpolicy.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Directory $file) -PathType Leaf)) {
            throw "Self-contained publish output is missing $file in $Directory."
        }
    }
    if ($Desktop -and -not (Test-Path -LiteralPath (Join-Path $Directory 'Microsoft.UI.Xaml.dll') -PathType Leaf)) {
        throw 'The Windows App SDK runtime was not included in the desktop publish output.'
    }
    if (-not (Test-Path -LiteralPath (Join-Path $Directory '.playwright\node\win32_x64\node.exe') -PathType Leaf)) {
        throw 'The published Playwright driver is incomplete.'
    }
}

if (-not $InnoCompiler) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $InnoCompiler = $command.Source }
    if (-not $InnoCompiler) {
        foreach ($directory in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
            if (-not $directory) { continue }
            foreach ($major in @(6, 7)) {
                $candidate = Join-Path $directory "Inno Setup $major\ISCC.exe"
                if (Test-Path -LiteralPath $candidate -PathType Leaf) { $InnoCompiler = $candidate; break }
            }
            if ($InnoCompiler) { break }
        }
    }
}
if (-not $InnoCompiler) { throw 'Install Inno Setup 6.3 or later, or supply -InnoCompiler.' }
$InnoCompiler = (Resolve-Path -LiteralPath $InnoCompiler).ProviderPath
$PostgresDirectory = (Resolve-Path -LiteralPath $PostgresDirectory).ProviderPath
$VcRedistPath = (Resolve-Path -LiteralPath $VcRedistPath).ProviderPath
$EdgeInstallerPath = (Resolve-Path -LiteralPath $EdgeInstallerPath).ProviderPath

foreach ($file in @((Join-Path $PSScriptRoot 'Build-DatabaseBundle.ps1'), (Join-Path $PSScriptRoot 'Initialize-Database.ps1'),
    (Join-Path $PSScriptRoot 'Manage-Installation.ps1'), (Join-Path $root 'TestFusion.Worker\Manage-WindowsService.ps1'))) {
    $tokens = $null
    $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile($file, [ref]$tokens, [ref]$errors) | Out-Null
    if ($errors.Count -gt 0) { throw "Invalid PowerShell script: $file - $($errors[0].Message)" }
}

Assert-MicrosoftPackage $VcRedistPath '.exe'
Assert-MicrosoftPackage $EdgeInstallerPath '.msi'
Assert-ReleaseSettings

foreach ($name in @('postgres', 'pg_ctl', 'pg_isready', 'psql', 'pg_dump', 'initdb')) {
    if (-not (Test-Path -LiteralPath (Join-Path $PostgresDirectory "bin\$name.exe") -PathType Leaf)) {
        throw "The extracted PostgreSQL distribution is missing bin\$name.exe."
    }
}
foreach ($name in @('lib', 'share')) {
    if (-not (Test-Path -LiteralPath (Join-Path $PostgresDirectory $name) -PathType Container)) {
        throw "The extracted PostgreSQL distribution is missing $name."
    }
}
if ((Test-Path -LiteralPath (Join-Path $PostgresDirectory 'data')) -or
    (Get-ChildItem -LiteralPath $PostgresDirectory -Filter 'PG_VERSION' -File -Recurse -Force | Select-Object -First 1)) {
    throw 'Supply the clean PostgreSQL binary ZIP distribution, not an installed database directory.'
}
$postgres = Join-Path $PostgresDirectory 'bin\postgres.exe'
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead($postgres))
try {
    if ($reader.ReadUInt16() -ne 0x5A4D) { throw 'Invalid PostgreSQL executable.' }
    $reader.BaseStream.Position = 0x3C
    $peOffset = $reader.ReadInt32()
    $reader.BaseStream.Position = $peOffset
    if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) {
        throw 'The PostgreSQL distribution must be Windows x64.'
    }
} finally { $reader.Dispose() }

New-Item -ItemType Directory -Path $payload, $output -Force | Out-Null
Push-Location $root
try {
    Invoke-CheckedCommand 'dotnet' @('test', 'TestFusion.Tests/TestFusion.Tests.csproj', '-c', 'Release', '--filter', 'Category!=Integration')

    $desktop = Join-Path $payload 'Desktop'
    $worker = Join-Path $payload 'Worker'
    Invoke-CheckedCommand 'dotnet' @('publish', 'TestFusion.Maui/TestFusion.Maui.csproj', '-c', 'Release',
        '-f', 'net10.0-windows10.0.19041.0', "-p:RuntimeIdentifierOverride=$runtime", '-p:WindowsPackageType=None',
        '-p:WindowsAppSDKSelfContained=true', '--self-contained', 'true', '-p:PublishSingleFile=false',
        "-p:Version=$Version", "-p:ApplicationDisplayVersion=$numericVersion", '-o', $desktop)
    Assert-PublishOutput $desktop 'TestFusion.Maui.exe' -Desktop

    Invoke-CheckedCommand 'dotnet' @('publish', 'TestFusion.Worker/TestFusion.Worker.csproj', '-c', 'Release',
        '-r', $runtime, '--self-contained', 'true', '-p:PublishSingleFile=false', "-p:Version=$Version", '-o', $worker)
    Assert-PublishOutput $worker 'TestFusion.Worker.exe'

    foreach ($directory in @($desktop, $worker)) {
        Get-ChildItem -LiteralPath $directory -Filter 'appsettings.*.json' -File | Remove-Item -Force
        Get-ChildItem -LiteralPath $directory -Filter '*.pdb' -File -Recurse | Remove-Item -Force
    }

    & (Join-Path $PSScriptRoot 'Build-DatabaseBundle.ps1') -Runtime $runtime -OutputPath (Join-Path $payload 'TestFusion.DatabaseMigrations.exe')
    foreach ($script in @('Initialize-Database.ps1', 'Manage-Installation.ps1')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination $payload
    }
    Copy-Item -LiteralPath (Join-Path $root 'TestFusion.Worker\Manage-WindowsService.ps1') -Destination $payload
    $postgresPayload = Join-Path $payload 'PostgreSQL'
    New-Item -ItemType Directory -Path $postgresPayload -Force | Out-Null
    Get-ChildItem -LiteralPath $PostgresDirectory -Force | Copy-Item -Destination $postgresPayload -Recurse -Force
    Copy-Item -LiteralPath $VcRedistPath -Destination (Join-Path $payload 'vc_redist.x64.exe')
    Copy-Item -LiteralPath $EdgeInstallerPath -Destination (Join-Path $payload 'MicrosoftEdgeEnterpriseX64.msi')

    Invoke-CheckedCommand $InnoCompiler @("/DPayloadDir=$payload", "/DInstallerOutput=$output", "/DAppVersion=$Version",
        "/DNumericVersion=$numericVersion", (Join-Path $PSScriptRoot 'TestFusion.iss'))
    $name = "TestFusion-Setup-$Version-x64.exe"
    $installer = Join-Path $output $name
    if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) { throw 'Inno Setup did not produce the expected installer.' }
    Move-Item -LiteralPath $installer -Destination (Join-Path $publish $name) -Force
    Get-FileHash -LiteralPath (Join-Path $publish $name) -Algorithm SHA256
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
