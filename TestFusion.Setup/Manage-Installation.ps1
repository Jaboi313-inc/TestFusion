#Requires -Version 5.1
#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [ValidateSet('Install', 'Uninstall')]
    [string]$Action = 'Install'
)

$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess) { throw 'Run this script in 64-bit Windows PowerShell.' }
$programFiles = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFiles)
$commonData = [Environment]::GetFolderPath([Environment+SpecialFolder]::CommonApplicationData)
$installRoot = Join-Path $programFiles 'TestFusion'
$dataRoot = Join-Path $commonData 'TestFusion'
$desktopDirectory = Join-Path $installRoot 'Desktop'
$workerDirectory = Join-Path $installRoot 'Worker'
$postgresDirectory = Join-Path $installRoot 'PostgreSQL'
$workerConfig = Join-Path $workerDirectory 'appsettings.Production.json'
$sharedConfig = Join-Path $dataRoot 'installation.json'
$databaseSetup = Join-Path $dataRoot 'PostgreSQL\setup'
$databaseState = Join-Path $databaseSetup 'instance.json'
$databaseData = Join-Path $dataRoot 'PostgreSQL\data'
$privateConfig = Join-Path $databaseSetup 'database.json'
$workerService = 'TestFusionWorker'
$databaseService = 'TestFusionPostgreSQL'

function Write-Phase {
    param([string]$Phase)
    Write-Host "TFSETUP:$Phase"
}

function Invoke-CheckedCommand {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $File) failed (exit code $LASTEXITCODE)." }
}

function Assert-RegularPath {
    param([string]$Path)
    if ((Test-Path -LiteralPath $Path) -and ((Get-Item -LiteralPath $Path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Installation paths must not be reparse points: $Path"
    }
}

function Assert-PlainDirectory {
    param([string]$Path)
    Assert-RegularPath $Path
    if (Test-Path -LiteralPath $Path) {
        if (-not (Test-Path -LiteralPath $Path -PathType Container)) { throw "Expected an installation directory: $Path" }
        $link = Get-ChildItem -LiteralPath $Path -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint } | Select-Object -First 1
        if ($link) { throw "Unexpected reparse point in installation directory: $Path" }
    }
}

function Get-ManagedService {
    param([string]$Name)
    $service = Get-CimInstance -ClassName Win32_Service -Filter "Name='$Name'"
    if (-not $service) { return $null }
    $expectedImage = if ($Name -eq $workerService) {
        '"' + (Join-Path $workerDirectory 'TestFusion.Worker.exe') + '"'
    } else {
        '"' + (Join-Path $postgresDirectory 'bin\pg_ctl.exe') + '"'
    }
    $pathMatches = if ($Name -eq $workerService) {
        $service.PathName -eq $expectedImage
    } else {
        $service.PathName.StartsWith($expectedImage + ' ', [StringComparison]::OrdinalIgnoreCase) -and
            $service.PathName.IndexOf('"' + $databaseData + '"', [StringComparison]::OrdinalIgnoreCase) -ge 0
    }
    if (-not $pathMatches -or $service.StartName -notin @('NT AUTHORITY\LocalService', 'NT AUTHORITY\LOCAL SERVICE')) {
        throw "The existing $Name service is not managed by this TestFusion installation."
    }
    return $service
}

function Stop-ManagedService {
    param([string]$Name)
    if (Get-ManagedService $Name) {
        $service = Get-Service -Name $Name
        try {
            if ($service.Status -ne 'Stopped') { Stop-Service -Name $Name }
            $service.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Stopped, [TimeSpan]::FromMinutes(3))
        } finally { $service.Dispose() }
    }
}

function Assert-DesktopClosed {
    if (Get-Process -Name 'TestFusion.Maui' -ErrorAction SilentlyContinue) {
        throw 'Close TestFusion before continuing.'
    }
}

function Get-DesktopUserSid {
    $sessionId = [Diagnostics.Process]::GetCurrentProcess().SessionId
    if ($sessionId -eq 0) { throw 'Run setup from the Windows desktop of the intended TestFusion user.' }
    $shells = Get-CimInstance -ClassName Win32_Process -Filter "Name='explorer.exe' AND SessionId=$sessionId"
    $sids = @($shells | ForEach-Object {
        $owner = Invoke-CimMethod -InputObject $_ -MethodName GetOwnerSid
        if ($owner.ReturnValue -eq 0 -and $owner.Sid) { $owner.Sid }
    } | Sort-Object -Unique)
    if ($sids.Count -ne 1 -or $sids[0] -in @('S-1-5-18', 'S-1-5-19', 'S-1-5-20')) {
        throw 'Could not identify the signed-in desktop user. Run setup from that Windows desktop.'
    }
    return ([System.Security.Principal.SecurityIdentifier]::new($sids[0])).Value
}

function Assert-ManagedConfiguration {
    if (Test-Path -LiteralPath $sharedConfig -PathType Leaf) {
        $configuration = Get-Content -LiteralPath $sharedConfig -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($configuration.InstallationSettings.DatabaseServiceName -ne $databaseService -or
            $configuration.StorageSettings.DataProtectionKeysPath -ne (Join-Path $dataRoot 'DataProtectionKeys') -or
            $configuration.StorageSettings.LogDirectory -ne (Join-Path $dataRoot 'logs') -or
            -not (Test-Path -LiteralPath $databaseState -PathType Leaf)) {
            throw 'The existing TestFusion configuration uses a database not managed by this installer.'
        }
    }
    if (Test-Path -LiteralPath $workerConfig -PathType Leaf) {
        $configuration = Get-Content -LiteralPath $workerConfig -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($configuration.InstallationSettings.UseSharedConfiguration -ne $true -or
            -not (Test-Path -LiteralPath $sharedConfig -PathType Leaf)) {
            throw 'The existing Worker has a separate configuration. No existing configuration was overwritten.'
        }
    }
    if ((Get-ManagedService $workerService) -and -not (Test-Path -LiteralPath $workerConfig -PathType Leaf)) {
        throw 'The existing Worker is missing its managed configuration.'
    }
    if ((Get-ManagedService $databaseService) -and -not (Test-Path -LiteralPath $databaseState -PathType Leaf)) {
        throw 'The existing database is missing its managed installation state.'
    }
}

function Initialize-DataRoot {
    if ((Test-Path -LiteralPath $databaseState -PathType Leaf) -or (Test-Path -LiteralPath $sharedConfig -PathType Leaf)) { return }
    if ((Test-Path -LiteralPath $dataRoot) -and @(Get-ChildItem -LiteralPath $dataRoot -Force).Count -gt 0) {
        throw 'Existing application data was found without managed database state. No data was modified.'
    }
    New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
    $administrators = [System.Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
    $acl = Get-Acl -LiteralPath $dataRoot
    $acl.SetOwner($administrators)
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($rule in @($acl.Access)) { $acl.RemoveAccessRuleSpecific($rule) }
    foreach ($sid in @($administrators, [System.Security.Principal.SecurityIdentifier]::new('S-1-5-18'))) {
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new($sid, 'FullControl',
            'ContainerInherit, ObjectInherit', 'None', 'Allow')
        $acl.AddAccessRule($rule)
    }
    $installerSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
    $rule = [System.Security.AccessControl.FileSystemAccessRule]::new($installerSid,
        [System.Security.AccessControl.FileSystemRights]::ReadAndExecute, [System.Security.AccessControl.AccessControlType]::Allow)
    $acl.AddAccessRule($rule)
    Set-Acl -LiteralPath $dataRoot -AclObject $acl
}

function Assert-DesktopAccess {
    param([string]$Sid)
    if (-not (Test-Path -LiteralPath $sharedConfig -PathType Leaf)) { return }
    $rules = (Get-Acl -LiteralPath $sharedConfig).GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier])
    $permitted = $rules | Where-Object {
        $_.IdentityReference.Value -eq $Sid -and
        $_.AccessControlType -eq 'Allow' -and
        ($_.FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::ReadData)
    }
    if (-not $permitted) { throw 'This TestFusion installation belongs to a different Windows user.' }
}

function Test-MachineEdge {
    foreach ($directory in @([Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86), $programFiles)) {
        if ($directory -and (Test-Path -LiteralPath (Join-Path $directory 'Microsoft\Edge\Application\msedge.exe') -PathType Leaf)) {
            return $true
        }
    }
    return $false
}

function Install-Prerequisites {
    $vc = Join-Path $PSScriptRoot 'vc_redist.x64.exe'
    $edge = Join-Path $PSScriptRoot 'MicrosoftEdgeEnterpriseX64.msi'
    foreach ($path in @($vc, $edge)) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'The installer is missing a runtime prerequisite.' }
    }

    $process = Start-Process -FilePath $vc -ArgumentList '/install', '/quiet', '/norestart' -Wait -PassThru
    if ($process.ExitCode -in @(3010, 1641)) { return 3010 }
    if ($process.ExitCode -eq 1638) {
        $runtime = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64' -ErrorAction SilentlyContinue
        if ($runtime.Installed -ne 1) { throw 'The Visual C++ x64 runtime could not be verified.' }
    } elseif ($process.ExitCode -ne 0) {
        throw "Visual C++ runtime installation failed (exit code $($process.ExitCode))."
    }

    if (-not (Test-MachineEdge)) {
        $process = Start-Process -FilePath (Join-Path ([Environment]::SystemDirectory) 'msiexec.exe') -ArgumentList '/i', ('"{0}"' -f $edge), '/qn', '/norestart', 'ALLUSERS=1' -Wait -PassThru
        if ($process.ExitCode -in @(3010, 1641)) { return 3010 }
        if ($process.ExitCode -ne 0) { throw "Microsoft Edge installation failed (exit code $($process.ExitCode))." }
        if (-not (Test-MachineEdge)) { throw 'Microsoft Edge was not installed for the machine.' }
    }
    return 0
}

function Install-Desktop {
    $source = Join-Path $PSScriptRoot 'Desktop'
    $id = [Guid]::NewGuid().ToString('N')
    $stage = Join-Path $installRoot "Desktop.staging-$id"
    $previous = Join-Path $installRoot "Desktop.previous-$id"
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    try {
        Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $stage -Recurse -Force
        if (-not (Test-Path -LiteralPath (Join-Path $stage 'TestFusion.Maui.exe') -PathType Leaf)) {
            throw 'The desktop publish output is incomplete.'
        }
        Assert-DesktopClosed
        if (Test-Path -LiteralPath $desktopDirectory) {
            Move-Item -LiteralPath $desktopDirectory -Destination $previous
        }
        try {
            Move-Item -LiteralPath $stage -Destination $desktopDirectory
        } catch {
            if (Test-Path -LiteralPath $previous) { Move-Item -LiteralPath $previous -Destination $desktopDirectory }
            throw
        }
        if (Test-Path -LiteralPath $previous) { Remove-Item -LiteralPath $previous -Recurse -Force }
    } finally {
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    }
}

function Remove-ManagedComponents {
    if (-not (Test-Path -LiteralPath $databaseState -PathType Leaf) -or -not (Test-Path -LiteralPath $sharedConfig -PathType Leaf)) {
        throw 'Managed installation state is missing. No installation files were removed.'
    }

    Write-Phase 'remove'
    Stop-ManagedService $workerService
    if (Get-Process -Name 'TestFusion.Worker' -ErrorAction SilentlyContinue) { throw 'Stop the console Worker before uninstalling.' }
    Stop-ManagedService $databaseService

    foreach ($name in @($workerService, $databaseService)) {
        if (Get-ManagedService $name) {
            Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('delete', $name)
        }
    }
    foreach ($directory in @($desktopDirectory, $workerDirectory, $postgresDirectory)) {
        if (Test-Path -LiteralPath $directory) { Remove-Item -LiteralPath $directory -Recurse -Force }
    }

    Write-Host 'TestFusion binaries and services removed. Application data, database backups, shared configuration, keys and logs were retained.'
}

foreach ($path in @($installRoot, $dataRoot, (Split-Path -Parent $databaseData), $databaseData, $databaseSetup, $databaseState, $privateConfig, $sharedConfig, $workerConfig)) {
    Assert-RegularPath $path
}
foreach ($directory in @($desktopDirectory, $workerDirectory, $postgresDirectory, (Join-Path $dataRoot 'DataProtectionKeys'), (Join-Path $dataRoot 'logs'))) { Assert-PlainDirectory $directory }
Assert-DesktopClosed
Assert-ManagedConfiguration
if ($Action -eq 'Uninstall') {
    Remove-ManagedComponents
    exit 0
}

$desktopUserSid = Get-DesktopUserSid
Assert-DesktopAccess $desktopUserSid

foreach ($name in @('Desktop\TestFusion.Maui.exe', 'Worker\TestFusion.Worker.exe', 'PostgreSQL\bin\postgres.exe',
    'TestFusion.DatabaseMigrations.exe', 'Initialize-Database.ps1', 'Manage-WindowsService.ps1')) {
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $name) -PathType Leaf)) { throw "The installer is missing $name." }
}

Write-Phase 'prerequisites'
$restart = Install-Prerequisites
if ($restart -eq 3010) { exit 3010 }
Initialize-DataRoot

Stop-ManagedService $workerService
if (Get-Process -Name 'TestFusion.Worker' -ErrorAction SilentlyContinue) { throw 'Stop the console Worker before continuing.' }
# Prevent automatic synchronization if an update is interrupted during migration.
if (Get-ManagedService $workerService) {
    Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('config', $workerService, 'start=', 'demand')
}

try {
    Write-Phase 'database'
    $databaseConfiguration = & (Join-Path $PSScriptRoot 'Initialize-Database.ps1') -PostgresDirectory (Join-Path $PSScriptRoot 'PostgreSQL') -MigrationBundle (Join-Path $PSScriptRoot 'TestFusion.DatabaseMigrations.exe')
    if ($databaseConfiguration -isnot [string] -or $databaseConfiguration -ne $privateConfig -or -not (Test-Path -LiteralPath $privateConfig -PathType Leaf)) {
        throw 'The database did not return its managed installation configuration.'
    }

    Write-Phase 'synchronization'
    $workerArguments = @{
        Action = if (Get-ManagedService $workerService) { 'Update' } else { 'Install' }
        PublishedDirectory = Join-Path $PSScriptRoot 'Worker'
        NoStart = $true
        DeferAutoStart = $true
    }
    if (-not (Test-Path -LiteralPath $workerConfig -PathType Leaf)) {
        $workerArguments.UseSharedConfiguration = $true
        if (-not (Test-Path -LiteralPath $sharedConfig -PathType Leaf)) {
            $workerArguments.ConfigurationFile = $privateConfig
            $workerArguments.DesktopUserSid = $desktopUserSid
        }
    }
    & (Join-Path $PSScriptRoot 'Manage-WindowsService.ps1') @workerArguments | Out-Host

    Write-Phase 'desktop'
    Install-Desktop

    Write-Phase 'starting'
    Start-Service -Name $workerService
    $worker = Get-Service -Name $workerService
    try {
        $worker.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Running, [TimeSpan]::FromSeconds(60))
    } finally { $worker.Dispose() }
    Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('config', $workerService, 'start=', 'delayed-auto')
} catch {
    # Never restart an interrupted installation using potentially mismatched binaries.
    if (Get-ManagedService $workerService) {
        try {
            Stop-ManagedService $workerService
            Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('config', $workerService, 'start=', 'demand')
        } catch { Write-Warning 'The Worker could not be stopped after the installation failed.' }
    }
    throw
} finally {
    # The migration input contains a connection string and is no longer needed.
    if (Test-Path -LiteralPath $privateConfig -PathType Leaf) { Remove-Item -LiteralPath $privateConfig -Force }
}

Write-Host 'TestFusion installation completed.'
