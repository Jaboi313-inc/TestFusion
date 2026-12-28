#Requires -Version 5.1
#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [ValidateSet('Install', 'Update', 'Uninstall')]
    [string]$Action = 'Install',
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',
    [string]$DataProtectionKeysPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'DataProtectionKeys'),
    [string]$LogDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'logs'),
    [string]$PublishedDirectory,
    [string]$ConfigurationFile,
    [switch]$UseSharedConfiguration,
    [string]$DesktopUserSid,
    [switch]$NoStart,
    [switch]$DeferAutoStart,
    [string]$InstallRoot
)

$ErrorActionPreference = 'Stop'
if ($DeferAutoStart -and -not $NoStart) { throw '-DeferAutoStart requires -NoStart.' }
$serviceName = 'TestFusionWorker'
if (-not [Environment]::Is64BitProcess) { throw 'Run this script in 64-bit Windows PowerShell.' }
$programFiles = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFiles)
if (-not $InstallRoot) { $InstallRoot = Join-Path $programFiles 'TestFusion' }
$installDirectory = Join-Path $InstallRoot 'Worker'
$executable = Join-Path $installDirectory 'TestFusion.Worker.exe'
$configPath = Join-Path $installDirectory 'appsettings.Production.json'
$sharedConfigDirectory = Join-Path ([System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::CommonApplicationData)) 'TestFusion'
$sharedConfigPath = Join-Path $sharedConfigDirectory 'installation.json'
$sessionPath = Join-Path $sharedConfigDirectory 'Worker\playwright-session'

function Invoke-CheckedCommand {
    param([string]$File, [string[]]$Arguments)
    if ($File -in @('sc.exe', 'icacls.exe')) { $File = Join-Path ([Environment]::SystemDirectory) $File }
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File failed (exit code $LASTEXITCODE)." }
}

function Set-PrivateAccess {
    param([string]$Path, [string]$ServiceSid, [switch]$Writable, [string]$ReadUserSid)

    $acl = Get-Acl -LiteralPath $Path
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($rule in @($acl.Access)) { $acl.RemoveAccessRuleSpecific($rule) }

    $inheritance = if ((Get-Item -LiteralPath $Path).PSIsContainer) {
        [System.Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
    } else { [System.Security.AccessControl.InheritanceFlags]::None }

    $permissions = @{
        'S-1-5-18' = 'FullControl'
        'S-1-5-32-544' = 'FullControl'
    }
    if ($ServiceSid) {
        $permissions[$ServiceSid] = if ($Writable) { 'Modify' } else { 'ReadAndExecute' }
    }
    if ($ReadUserSid -and -not $permissions.ContainsKey($ReadUserSid)) {
        $permissions[$ReadUserSid] = 'ReadAndExecute'
    }

    foreach ($entry in $permissions.GetEnumerator()) {
        $sid = [System.Security.Principal.SecurityIdentifier]::new($entry.Key)
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new(
            $sid, [System.Security.AccessControl.FileSystemRights]$entry.Value,
            $inheritance, [System.Security.AccessControl.PropagationFlags]::None,
            [System.Security.AccessControl.AccessControlType]::Allow)
        $acl.AddAccessRule($rule)
    }
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Stop-WorkerService {
    $service = Get-Service -Name $serviceName
    if ($service.Status -ne 'Stopped') {
        Stop-Service -Name $serviceName
        $service.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Stopped, [TimeSpan]::FromMinutes(3))
    }
}

function Get-DirectoryPath {
    param([string]$Path)
    if ($Path -notmatch '^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+\\)') {
        throw 'Storage directories must use absolute paths.'
    }
    $fullPath = [System.IO.Path]::GetFullPath($Path)
    if ($fullPath -eq [System.IO.Path]::GetPathRoot($fullPath)) { throw 'Use a dedicated storage directory, not a drive root.' }
    return $fullPath.TrimEnd('\', '/')
}

function Initialize-SharedConfiguration {
    param([string]$SourcePath, [string]$UserSid)

    $source = Get-Content -LiteralPath $SourcePath -Raw -Encoding UTF8 | ConvertFrom-Json
    $connection = $source.ConnectionStrings.PostGresConnection
    if ([string]::IsNullOrWhiteSpace($connection)) { throw 'The connection string cannot be empty.' }

    $keys = Join-Path $sharedConfigDirectory 'DataProtectionKeys'
    $logs = Join-Path $sharedConfigDirectory 'logs'
    $configuration = @{
        ConnectionStrings = @{ PostGresConnection = $connection }
        StorageSettings = @{ DataProtectionKeysPath = $keys; LogDirectory = $logs }
    }
    if ($source.InstallationSettings.DatabaseServiceName) {
        if ($source.InstallationSettings.DatabaseServiceName -ne 'TestFusionPostgreSQL') {
            throw 'Unexpected managed database service name.'
        }
        $configuration['InstallationSettings'] = @{ DatabaseServiceName = 'TestFusionPostgreSQL' }
    }
    $configurationJson = $configuration | ConvertTo-Json -Depth 4

    New-Item -ItemType Directory -Path $sharedConfigDirectory -Force | Out-Null
    Set-PrivateAccess $sharedConfigDirectory -ReadUserSid $UserSid
    if ($configuration.InstallationSettings.DatabaseServiceName -eq 'TestFusionPostgreSQL') {
        $databaseServiceSid = ([System.Security.Principal.NTAccount]::new('NT SERVICE', 'TestFusionPostgreSQL')).Translate([System.Security.Principal.SecurityIdentifier]).Value
        Invoke-CheckedCommand 'icacls.exe' @($sharedConfigDirectory, '/grant:r', ('*{0}:RX' -f $databaseServiceSid))
    }

    foreach ($directory in @($keys, $logs)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        Invoke-CheckedCommand 'icacls.exe' @($directory, '/grant:r', ('*{0}:(OI)(CI)M' -f $UserSid), '/T')
    }

    New-Item -ItemType File -Path $sharedConfigPath | Out-Null
    Set-PrivateAccess $sharedConfigPath -ReadUserSid $UserSid
    [System.IO.File]::WriteAllText($sharedConfigPath, $configurationJson, [System.Text.UTF8Encoding]::new($false))
}

$existingService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($existingService) {
    $registered = Get-CimInstance -ClassName Win32_Service -Filter "Name='$serviceName'"
    if ($registered.PathName -ne ('"{0}"' -f $executable) -or $registered.StartName -notin @('NT AUTHORITY\LocalService', 'NT AUTHORITY\LOCAL SERVICE')) {
        throw 'The installed Worker uses a different application directory or service account. Specify its existing installation root.'
    }
}

if ($Action -eq 'Uninstall') {
    if ($existingService) {
        Stop-WorkerService
        Invoke-CheckedCommand 'sc.exe' @('delete', $serviceName)
    }
    Write-Host 'Service removed. Installed files, credentials, database, keys and logs have been retained.'
    return
}

if ($Action -eq 'Install' -and $existingService) { throw 'Service already exists. Use -Action Update.' }
if ($Action -eq 'Update' -and -not $existingService) { throw 'Service not installed. Use -Action Install.' }
if ((Test-Path -LiteralPath $configPath -PathType Leaf) -and ($PSBoundParameters.ContainsKey('DataProtectionKeysPath') -or $PSBoundParameters.ContainsKey('LogDirectory'))) {
    throw 'The existing installation configuration is preserved. Do not specify new storage paths.'
}
if ($ConfigurationFile -and (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'The existing installation configuration is preserved. Do not supply a configuration file.'
}
if ($ConfigurationFile -and ($PSBoundParameters.ContainsKey('DataProtectionKeysPath') -or $PSBoundParameters.ContainsKey('LogDirectory'))) {
    throw 'Specify shared storage directories in the configuration file instead of passing separate paths.'
}
if ($UseSharedConfiguration -and ($PSBoundParameters.ContainsKey('DataProtectionKeysPath') -or $PSBoundParameters.ContainsKey('LogDirectory'))) {
    throw 'Shared installation mode uses the shared configuration and its storage paths.'
}
if ($UseSharedConfiguration -and (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'The existing service configuration is preserved. Omit -UseSharedConfiguration when updating.'
}
if ($DesktopUserSid -and (-not $UseSharedConfiguration -or -not $ConfigurationFile)) {
    throw '-DesktopUserSid is only used when provisioning a new shared configuration.'
}
if ($UseSharedConfiguration -and $ConfigurationFile) {
    if (Test-Path -LiteralPath $sharedConfigPath -PathType Leaf) {
        throw 'Shared installation configuration already exists. Omit -ConfigurationFile to retain it.'
    }
    if (-not $DesktopUserSid) { throw 'Specify the SID of the intended desktop user with -DesktopUserSid.' }
    $DesktopUserSid = ([System.Security.Principal.SecurityIdentifier]::new($DesktopUserSid)).Value
} elseif ($UseSharedConfiguration -and -not (Test-Path -LiteralPath $sharedConfigPath -PathType Leaf)) {
    throw "Shared installation configuration not found: $sharedConfigPath"
}
if ($PublishedDirectory -and -not $ConfigurationFile -and -not $UseSharedConfiguration -and -not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'Installation from published files requires a shared or private installation configuration.'
}
if ($Action -eq 'Update' -and -not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw "Installed configuration not found: $configPath"
}

$stage = $null
try {
    if ($PublishedDirectory) {
        $publishOutput = (Resolve-Path -LiteralPath $PublishedDirectory).ProviderPath
        if ($publishOutput -eq $installDirectory) { throw 'The publish source must not be the installation directory.' }
    } else {
        $stage = Join-Path ([System.IO.Path]::GetTempPath()) ('TestFusionWorker-' + [Guid]::NewGuid().ToString('N'))
        Invoke-CheckedCommand 'dotnet' @('publish', (Join-Path $PSScriptRoot 'TestFusion.Worker.csproj'), '-c', 'Release', '-r', $Runtime, '--self-contained', 'true', '-o', $stage)
        $publishOutput = $stage
    }
    if (-not (Test-Path -LiteralPath (Join-Path $publishOutput 'TestFusion.Worker.exe') -PathType Leaf)) {
        throw 'Published Worker executable not found.'
    }

    if ($existingService) { Stop-WorkerService }
    if (Get-Process -Name 'TestFusion.Worker' -ErrorAction SilentlyContinue) {
        throw 'Stop the console Worker before installing or updating the service.'
    }

    New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
    Set-PrivateAccess $installDirectory
    Get-ChildItem -LiteralPath $publishOutput -Force |
        Where-Object { $_.Name -notin @('appsettings.Production.json', 'installation.json') } |
        Copy-Item -Destination $installDirectory -Recurse -Force

    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf) -and $UseSharedConfiguration) {
        if ($ConfigurationFile) {
            Initialize-SharedConfiguration $ConfigurationFile $DesktopUserSid
        }

        $serviceConfiguration = @{
            InstallationSettings = @{ UseSharedConfiguration = $true }
            SiteSettings = @{ SessionPath = Get-DirectoryPath $sessionPath }
        } | ConvertTo-Json -Depth 4

        New-Item -ItemType File -Path $configPath | Out-Null
        Set-PrivateAccess $configPath
        [System.IO.File]::WriteAllText($configPath, $serviceConfiguration, [System.Text.UTF8Encoding]::new($false))
    } elseif (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        $secureConnection = $null
        $pointer = [IntPtr]::Zero
        try {
            if ($ConfigurationFile) {
                $provided = Get-Content -LiteralPath $ConfigurationFile -Raw -Encoding UTF8 | ConvertFrom-Json
                $keys = Get-DirectoryPath $provided.StorageSettings.DataProtectionKeysPath
                $logs = Get-DirectoryPath $provided.StorageSettings.LogDirectory
                $connection = $provided.ConnectionStrings.PostGresConnection
            } else {
                $keys = Get-DirectoryPath $DataProtectionKeysPath
                $logs = Get-DirectoryPath $LogDirectory
                $secureConnection = Read-Host 'PostgreSQL connection string (same database as Web and MAUI)' -AsSecureString
                $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureConnection)
                $connection = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
            }

            $session = Get-DirectoryPath $sessionPath
            if ([string]::IsNullOrWhiteSpace($connection)) { throw 'The connection string cannot be empty.' }

            $configuration = @{
                ConnectionStrings = @{ PostGresConnection = $connection }
                StorageSettings = @{ DataProtectionKeysPath = $keys; LogDirectory = $logs }
                SiteSettings = @{ SessionPath = $session }
            } | ConvertTo-Json -Depth 4

            New-Item -ItemType File -Path $configPath | Out-Null
            Set-PrivateAccess $configPath
            [System.IO.File]::WriteAllText($configPath, $configuration, [System.Text.UTF8Encoding]::new($false))
        } finally {
            if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
            if ($secureConnection) { $secureConnection.Dispose() }
            Remove-Variable connection, configuration, provided -ErrorAction SilentlyContinue
        }
    }

    $configuration = Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $usesSharedConfiguration = $configuration.InstallationSettings.UseSharedConfiguration -eq $true
    $storageConfiguration = if ($usesSharedConfiguration) {
        Get-Content -LiteralPath $sharedConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
    } else { $configuration }
    $keys = Get-DirectoryPath $storageConfiguration.StorageSettings.DataProtectionKeysPath
    $logs = Get-DirectoryPath $storageConfiguration.StorageSettings.LogDirectory
    $session = Get-DirectoryPath $configuration.SiteSettings.SessionPath
    if (@(@($keys, $logs, $session) | Sort-Object -Unique).Count -ne 3) {
        throw 'The keys, logs and browser session must use separate directories.'
    }
    foreach ($directory in @($keys, $logs)) {
        if ($usesSharedConfiguration -and $sharedConfigPath.StartsWith($directory + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw 'The shared configuration file must not be inside a writable keys or logs directory.'
        }
        if ($directory.StartsWith($session + '\', [StringComparison]::OrdinalIgnoreCase) -or
            $session.StartsWith($directory + '\', [StringComparison]::OrdinalIgnoreCase) -or
            $directory.StartsWith($installDirectory + '\', [StringComparison]::OrdinalIgnoreCase) -or
            $installDirectory.StartsWith($directory + '\', [StringComparison]::OrdinalIgnoreCase) -or
            $directory -eq $installDirectory) {
            throw 'Shared directories must not overlap the installation or browser directories.'
        }
    }
    if ($keys.StartsWith($logs + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $logs.StartsWith($keys + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Shared keys and logs directories must not overlap.'
    }
    if ($session -ne (Get-DirectoryPath $sessionPath)) {
        throw 'The service browser must use its dedicated ProgramData directory.'
    }
    if ([string]::IsNullOrWhiteSpace($storageConfiguration.ConnectionStrings.PostGresConnection)) {
        throw 'Installed configuration does not contain a PostgreSQL connection string.'
    }

    if (-not $existingService) {
        $result = Invoke-CimMethod -ClassName Win32_Service -MethodName Create -Arguments @{
            Name = $serviceName
            DisplayName = 'TestFusion Worker'
            PathName = ('"{0}"' -f $executable)
            ServiceType = [byte]16
            ErrorControl = [byte]1
            StartMode = 'Manual'
            DesktopInteract = $false
            StartName = 'NT AUTHORITY\LocalService'
            StartPassword = ''
        }
        if ($result.ReturnValue -ne 0) { throw "Service creation failed (Win32_Service result $($result.ReturnValue))." }
    }

    Invoke-CheckedCommand 'sc.exe' @('sidtype', $serviceName, 'unrestricted')
    $serviceSid = ([System.Security.Principal.NTAccount]::new('NT SERVICE', $serviceName)).Translate([System.Security.Principal.SecurityIdentifier]).Value

    Set-PrivateAccess $installDirectory $serviceSid
    Set-PrivateAccess $configPath $serviceSid
    if ($usesSharedConfiguration) {
        Invoke-CheckedCommand 'icacls.exe' @($sharedConfigDirectory, '/grant:r', ('*{0}:RX' -f $serviceSid))
        Invoke-CheckedCommand 'icacls.exe' @($sharedConfigPath, '/grant:r', ('*{0}:R' -f $serviceSid))
    }
    foreach ($directory in @($keys, $logs)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        Invoke-CheckedCommand 'icacls.exe' @($directory, '/grant:r', ('*{0}:(OI)(CI)M' -f $serviceSid), '/T')
    }

    New-Item -ItemType Directory -Path $session -Force | Out-Null
    Set-PrivateAccess (Split-Path -Parent $session) $serviceSid
    Set-PrivateAccess $session $serviceSid -Writable

    Invoke-CheckedCommand 'sc.exe' @('description', $serviceName, 'Automatically synchronizes CarbonX reports for TestFusion.')
    if ($usesSharedConfiguration -and $storageConfiguration.InstallationSettings.DatabaseServiceName) {
        if ($storageConfiguration.InstallationSettings.DatabaseServiceName -ne 'TestFusionPostgreSQL' -or
            -not (Get-Service -Name 'TestFusionPostgreSQL' -ErrorAction SilentlyContinue)) {
            throw 'The managed TestFusion database service is not available.'
        }
        Invoke-CheckedCommand 'sc.exe' @('config', $serviceName, 'depend=', 'TestFusionPostgreSQL')
    }
    $startMode = if ($DeferAutoStart) { 'demand' } else { 'delayed-auto' }
    Invoke-CheckedCommand 'sc.exe' @('config', $serviceName, 'start=', $startMode)
    if (-not $NoStart) { Start-Service -Name $serviceName }

    Get-Service -Name $serviceName
} finally {
    if ($stage -and (Test-Path -LiteralPath $stage)) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
