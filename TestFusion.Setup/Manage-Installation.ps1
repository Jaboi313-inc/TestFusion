#Requires -Version 5.1
#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [ValidateSet('Install', 'Uninstall')]
    [string]$Action = 'Install',
    [string]$InstallRoot,
    [switch]$RemoveData
)

$ErrorActionPreference = 'Stop'
if ($RemoveData -and $Action -ne 'Uninstall') { throw '-RemoveData requires -Action Uninstall.' }
if (-not [Environment]::Is64BitProcess) { throw 'Run this script in 64-bit Windows PowerShell.' }
$programFiles = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFiles)
$commonData = [Environment]::GetFolderPath([Environment+SpecialFolder]::CommonApplicationData)
$defaultInstallRoot = Join-Path $programFiles 'TestFusion'
if (-not $InstallRoot) { $InstallRoot = $defaultInstallRoot }
if ($InstallRoot -notmatch '^[A-Za-z]:[\\/]' -or $InstallRoot.Substring(2) -match '[:*?"<>|]') {
    throw 'Choose an absolute installation directory on a local drive.'
}
$fullInstallRoot = [System.IO.Path]::GetFullPath($InstallRoot)
$volumeRoot = [System.IO.Path]::GetPathRoot($fullInstallRoot)
$installRoot = $fullInstallRoot.TrimEnd('\', '/')
if ($installRoot -eq $volumeRoot.TrimEnd('\', '/')) { throw 'Choose a dedicated application directory, not the drive root.' }
$drive = [System.IO.DriveInfo]::new($volumeRoot)
if ($drive.DriveType -ne [System.IO.DriveType]::Fixed -or $drive.DriveFormat -ne 'NTFS') {
    throw 'Choose a directory on a fixed local NTFS drive.'
}
foreach ($protectedDirectory in @($commonData, [Environment]::GetFolderPath([Environment+SpecialFolder]::Windows))) {
    if ($installRoot -eq $protectedDirectory -or $installRoot.StartsWith($protectedDirectory + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $protectedDirectory.StartsWith($installRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Application binaries must not overlap Windows or ProgramData directories.'
    }
}
foreach ($protectedDirectory in @($programFiles, [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86))) {
    if ($protectedDirectory -and ($installRoot -eq $protectedDirectory -or $protectedDirectory.StartsWith($installRoot + '\', [StringComparison]::OrdinalIgnoreCase))) {
        throw 'Choose a dedicated directory within or outside Program Files.'
    }
}
$installMarker = Join-Path $installRoot '.testfusion-installation'
$removalMarker = Join-Path $installRoot '.testfusion-removal-pending'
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

function Assert-SafeInstallDirectory {
    param([string]$Path, [switch]$IsInstallRoot)
    if (-not (Test-Path -LiteralPath $Path)) { return }
    Assert-RegularPath $Path
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { throw "Expected a directory: $Path" }

    $trusted = @('S-1-5-18', 'S-1-5-32-544', 'S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464')
    $acl = Get-Acl -LiteralPath $Path
    if ($acl.GetOwner([System.Security.Principal.SecurityIdentifier]).Value -notin $trusted) {
        throw "The installation path has a non-administrative owner: $Path. Choose a new folder under a protected parent."
    }

    $unsafeRights = [System.Security.AccessControl.FileSystemRights]::DeleteSubdirectoriesAndFiles -bor
        [System.Security.AccessControl.FileSystemRights]::Delete -bor
        [System.Security.AccessControl.FileSystemRights]::ChangePermissions -bor
        [System.Security.AccessControl.FileSystemRights]::TakeOwnership -bor
        [System.Security.AccessControl.FileSystemRights]::WriteAttributes -bor
        [System.Security.AccessControl.FileSystemRights]::WriteExtendedAttributes
    if ($IsInstallRoot) {
        $unsafeRights = $unsafeRights -bor [System.Security.AccessControl.FileSystemRights]::WriteData -bor
            [System.Security.AccessControl.FileSystemRights]::AppendData
    }
    foreach ($rule in $acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier])) {
        if ($rule.AccessControlType -eq 'Allow' -and
            -not ($rule.PropagationFlags -band [System.Security.AccessControl.PropagationFlags]::InheritOnly) -and
            $rule.IdentityReference.Value -notin $trusted -and ($rule.FileSystemRights -band $unsafeRights)) {
            throw "The installation path can be replaced or modified by non-administrators: $Path. Choose a protected directory."
        }
    }
}

function New-ProtectedInstallDirectory {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path) { return }
    $security = [System.Security.AccessControl.DirectorySecurity]::new()
    $security.SetOwner([System.Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
    $security.SetAccessRuleProtection($true, $false)
    foreach ($entry in @(
        @{ Sid = 'S-1-5-18'; Rights = 'FullControl' },
        @{ Sid = 'S-1-5-32-544'; Rights = 'FullControl' },
        @{ Sid = 'S-1-5-11'; Rights = 'ReadAndExecute' },
        @{ Sid = 'S-1-5-19'; Rights = 'ReadAndExecute' }
    )) {
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new(
            [System.Security.Principal.SecurityIdentifier]::new($entry.Sid), $entry.Rights,
            'ContainerInherit, ObjectInherit', 'None', 'Allow')
        $security.AddAccessRule($rule)
    }
    [void][System.IO.Directory]::CreateDirectory($Path, $security)
    Assert-SafeInstallDirectory $Path -IsInstallRoot
}

function Get-InstallAncestors {
    $directories = [System.Collections.Generic.List[string]]::new()
    for ($parent = [System.IO.DirectoryInfo]::new($installRoot).Parent; $parent; $parent = $parent.Parent) {
        $directories.Insert(0, $parent.FullName)
    }
    return $directories.ToArray()
}

function Assert-InstallationLocation {
    foreach ($parent in Get-InstallAncestors) { Assert-SafeInstallDirectory $parent }
    Assert-SafeInstallDirectory $installRoot -IsInstallRoot
    Assert-RegularPath $installMarker
    if ((Test-Path -LiteralPath $installMarker) -and -not (Test-Path -LiteralPath $installMarker -PathType Leaf)) {
        throw 'The installation marker is not a regular file.'
    }

    if (Test-Path -LiteralPath $installRoot -PathType Container) {
        if (Test-Path -LiteralPath $installMarker -PathType Leaf) {
            if ((Get-Content -LiteralPath $installMarker -Raw).Trim() -ne 'TestFusion managed installation') {
                throw 'The installation marker is invalid.'
            }
        } elseif (@(Get-ChildItem -LiteralPath $installRoot -Force).Count -gt 0) {
            # Existing installations before directory selection was introduced used the default path.
            if ($installRoot -ne $defaultInstallRoot -or
                (-not (Get-ManagedService $workerService) -and -not (Get-ManagedService $databaseService))) {
                throw 'Choose a new, empty application directory. Existing files were not overwritten.'
            }
        }
    } elseif ($Action -eq 'Uninstall') {
        throw 'The managed application directory is missing.'
    }
}

function Initialize-InstallRoot {
    foreach ($parent in Get-InstallAncestors) {
        New-ProtectedInstallDirectory $parent
        Assert-SafeInstallDirectory $parent
    }
    New-ProtectedInstallDirectory $installRoot
    Assert-SafeInstallDirectory $installRoot -IsInstallRoot
    if (-not (Test-Path -LiteralPath $installMarker)) {
        [System.IO.File]::WriteAllText($installMarker, 'TestFusion managed installation')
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

function Assert-ManagedDataTree {
    param([string]$Path)
    Assert-RegularPath $Path
    foreach ($item in Get-ChildItem -LiteralPath $Path -Force) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Unexpected reparse point in application data: $($item.FullName)"
        }
        if ($item.PSIsContainer) { Assert-ManagedDataTree $item.FullName }
    }
}

function Remove-ManagedDataTree {
    param([string]$Path)
    Assert-RegularPath $Path
    foreach ($item in Get-ChildItem -LiteralPath $Path -Force) {
        Assert-RegularPath $item.FullName
        if ($item.PSIsContainer) { Remove-ManagedDataTree $item.FullName }
        else { Remove-Item -LiteralPath $item.FullName -Force }
    }
    # Delete only an empty directory; never recursively follow Windows links.
    Assert-RegularPath $Path
    [System.IO.Directory]::Delete($Path, $false)
}

function Remove-ManagedComponents {
    if (-not $removalPending -and
        (-not (Test-Path -LiteralPath $databaseState -PathType Leaf) -or -not (Test-Path -LiteralPath $sharedConfig -PathType Leaf))) {
        throw 'Managed installation state is missing. No installation files were removed.'
    }
    if ($RemoveData) {
        Assert-RegularPath $commonData
        Assert-SafeInstallDirectory $dataRoot -IsInstallRoot
    }

    Write-Phase 'remove'
    Stop-ManagedService $workerService
    if (Get-Process -Name 'TestFusion.Worker' -ErrorAction SilentlyContinue) { throw 'Stop the console Worker before uninstalling.' }
    Stop-ManagedService $databaseService
    if ($RemoveData -and (Test-Path -LiteralPath $dataRoot)) { Assert-ManagedDataTree $dataRoot }

    foreach ($name in @($workerService, $databaseService)) {
        if (Get-ManagedService $name) {
            Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('delete', $name)
        }
    }
    foreach ($directory in @($desktopDirectory, $workerDirectory, $postgresDirectory)) {
        if (Test-Path -LiteralPath $directory) { Remove-Item -LiteralPath $directory -Recurse -Force }
    }

    if ($RemoveData) {
        # Keep a protected marker so an interrupted data deletion can be retried.
        if (-not (Test-Path -LiteralPath $installMarker -PathType Leaf)) {
            [System.IO.File]::WriteAllText($installMarker, 'TestFusion managed installation')
        }
        if (-not $removalPending) {
            [System.IO.File]::WriteAllText($removalMarker, 'TestFusion managed data removal pending')
        }
        if (Test-Path -LiteralPath $dataRoot) {
            Assert-ManagedDataTree $dataRoot
            Remove-ManagedDataTree $dataRoot
        }
        Remove-Item -LiteralPath $removalMarker -Force
        Write-Host 'TestFusion binaries, services and managed application data removed.'
    } else {
        Write-Host 'TestFusion binaries and services removed. Application data, database backups, shared configuration, keys and logs were retained.'
    }
    if (Test-Path -LiteralPath $installMarker -PathType Leaf) { Remove-Item -LiteralPath $installMarker -Force }
}

Assert-InstallationLocation
Assert-RegularPath $removalMarker
$removalPending = Test-Path -LiteralPath $removalMarker
if ($removalPending) {
    if (-not (Test-Path -LiteralPath $removalMarker -PathType Leaf) -or
        (Get-Content -LiteralPath $removalMarker -Raw).Trim() -ne 'TestFusion managed data removal pending' -or
        -not (Test-Path -LiteralPath $installMarker -PathType Leaf)) {
        throw 'The removal marker is invalid.'
    }
    if ($Action -ne 'Uninstall' -or -not $RemoveData) {
        throw 'A previous complete removal was interrupted. Run uninstall again and choose to remove all data.'
    }
    if ((Get-ManagedService $workerService) -or (Get-ManagedService $databaseService)) {
        throw 'A managed service still exists. No application data was removed.'
    }
}
foreach ($path in @($installRoot, $dataRoot, (Split-Path -Parent $databaseData), $databaseData, $databaseSetup, $databaseState, $privateConfig, $sharedConfig, $workerConfig)) {
    Assert-RegularPath $path
}
foreach ($directory in @($desktopDirectory, $workerDirectory, $postgresDirectory, (Join-Path $dataRoot 'DataProtectionKeys'), (Join-Path $dataRoot 'logs'))) { Assert-PlainDirectory $directory }
Assert-DesktopClosed
if (-not $removalPending) { Assert-ManagedConfiguration }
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
Initialize-InstallRoot
Initialize-DataRoot

Stop-ManagedService $workerService
if (Get-Process -Name 'TestFusion.Worker' -ErrorAction SilentlyContinue) { throw 'Stop the console Worker before continuing.' }
# Prevent automatic synchronization if an update is interrupted during migration.
if (Get-ManagedService $workerService) {
    Invoke-CheckedCommand (Join-Path ([Environment]::SystemDirectory) 'sc.exe') @('config', $workerService, 'start=', 'demand')
}

try {
    Write-Phase 'database'
    $databaseConfiguration = & (Join-Path $PSScriptRoot 'Initialize-Database.ps1') -PostgresDirectory (Join-Path $PSScriptRoot 'PostgreSQL') -MigrationBundle (Join-Path $PSScriptRoot 'TestFusion.DatabaseMigrations.exe') -InstallRoot $installRoot
    if ($databaseConfiguration -isnot [string] -or $databaseConfiguration -ne $privateConfig -or -not (Test-Path -LiteralPath $privateConfig -PathType Leaf)) {
        throw 'The database did not return its managed installation configuration.'
    }

    Write-Phase 'synchronization'
    $workerArguments = @{
        Action = if (Get-ManagedService $workerService) { 'Update' } else { 'Install' }
        PublishedDirectory = Join-Path $PSScriptRoot 'Worker'
        InstallRoot = $installRoot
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
