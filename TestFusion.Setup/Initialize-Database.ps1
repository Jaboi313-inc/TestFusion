#Requires -Version 5.1
#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [string]$PostgresDirectory,
    [Parameter(Mandatory = $true)]
    [string]$MigrationBundle,
    [ValidateRange(1024, 65515)]
    [int]$PreferredPort = 55432,
    [string]$InstallRoot
)

$ErrorActionPreference = 'Stop'
$serviceName = 'TestFusionPostgreSQL'
if (-not [Environment]::Is64BitProcess) { throw 'Run this script in 64-bit Windows PowerShell.' }
$programFiles = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFiles)
$commonData = [System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::CommonApplicationData)
if (-not $InstallRoot) { $InstallRoot = Join-Path $programFiles 'TestFusion' }
$installDirectory = Join-Path $InstallRoot 'PostgreSQL'
$databaseRoot = Join-Path $commonData 'TestFusion\PostgreSQL'
$dataDirectory = Join-Path $databaseRoot 'data'
$setupDirectory = Join-Path $databaseRoot 'setup'
$statePath = Join-Path $setupDirectory 'instance.json'
$initializedPath = Join-Path $setupDirectory 'initialized'
$servicePermissionsPath = Join-Path $setupDirectory 'service-permissions'
$privateConfiguration = Join-Path $setupDirectory 'database.json'
$sharedConfiguration = Join-Path $commonData 'TestFusion\installation.json'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$installerSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$postgres = Join-Path $installDirectory 'bin\postgres.exe'
$pgCtl = Join-Path $installDirectory 'bin\pg_ctl.exe'
$pgIsReady = Join-Path $installDirectory 'bin\pg_isready.exe'
$psql = Join-Path $installDirectory 'bin\psql.exe'
$pgDump = Join-Path $installDirectory 'bin\pg_dump.exe'
$initdb = Join-Path $installDirectory 'bin\initdb.exe'
$requiredTools = @('postgres.exe', 'pg_ctl.exe', 'pg_isready.exe', 'psql.exe', 'pg_dump.exe', 'initdb.exe')

function Invoke-CheckedCommand {
    param([string]$File, [string[]]$Arguments)
    if ($File -in @('sc.exe', 'icacls.exe')) { $File = Join-Path ([Environment]::SystemDirectory) $File }
    & $File @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $File) failed (exit code $LASTEXITCODE)." }
}

function Set-PrivateAccess {
    param([string]$Path, [string]$AdditionalSid, [string]$Rights = 'ReadAndExecute')

    $acl = Get-Acl -LiteralPath $Path
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($rule in @($acl.Access)) { $acl.RemoveAccessRuleSpecific($rule) }

    $inheritance = if ((Get-Item -LiteralPath $Path -Force).PSIsContainer) {
        [System.Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
    } else { [System.Security.AccessControl.InheritanceFlags]::None }

    $permissions = @{
        'S-1-5-18' = 'FullControl'
        'S-1-5-32-544' = 'FullControl'
    }
    if ($AdditionalSid -and -not $permissions.ContainsKey($AdditionalSid)) {
        $permissions[$AdditionalSid] = $Rights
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

function Write-PrivateFile {
    param([string]$Path, [string]$Content)
    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType File -Path $Path | Out-Null
    }
    Set-PrivateAccess $Path
    [System.IO.File]::WriteAllText($Path, $Content, $utf8)
}

function Assert-RegularPath {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path) {
        $item = Get-Item -LiteralPath $Path -Force
        if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            throw "Installation paths must not be reparse points: $Path"
        }
    }
}

function New-Password {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) }
    finally { $rng.Dispose() }
    return ([System.BitConverter]::ToString($bytes)).Replace('-', '').ToLowerInvariant()
}

function Find-AvailablePort {
    for ($port = $PreferredPort; $port -lt ($PreferredPort + 20); $port++) {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $port)
        try {
            $listener.ExclusiveAddressUse = $true
            $listener.Start()
            return $port
        } catch [System.Net.Sockets.SocketException] {
            continue
        } finally { $listener.Stop() }
    }
    throw 'No available local PostgreSQL port was found.'
}

function Get-PostgresMajor {
    param([string]$Executable)
    $version = & $Executable --version
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '\(PostgreSQL\)\s+(\d+)') {
        throw 'Could not determine the PostgreSQL binary version.'
    }
    return [int]$Matches[1]
}

function Assert-Distribution {
    param([string]$Directory)
    foreach ($file in $requiredTools) {
        if (-not (Test-Path -LiteralPath (Join-Path $Directory "bin\$file") -PathType Leaf)) {
            throw "PostgreSQL distribution is missing bin\$file."
        }
    }
    foreach ($folder in @('lib', 'share')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Directory $folder) -PathType Container)) {
            throw "PostgreSQL distribution is missing $folder."
        }
    }
}

function Assert-DatabaseService {
    $registered = Get-CimInstance -ClassName Win32_Service -Filter "Name='$serviceName'"
    if (-not $registered -or
        $registered.PathName.IndexOf('"' + $pgCtl + '"', [StringComparison]::OrdinalIgnoreCase) -ne 0 -or
        $registered.PathName.IndexOf('"' + $dataDirectory + '"', [StringComparison]::OrdinalIgnoreCase) -lt 0 -or
        $registered.StartName -ne 'NT AUTHORITY\LocalService') {
        throw 'The existing database service does not match the TestFusion installation.'
    }
}

function Wait-ForDatabase {
    param([int]$Port)
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    do {
        $service = Get-Service -Name $serviceName
        if ($service.Status -eq 'Stopped') { throw 'The TestFusion database service stopped during startup.' }
        & $pgIsReady -q -h 127.0.0.1 -p $Port -U postgres -d postgres -t 2
        if ($LASTEXITCODE -eq 0) { return }
        Start-Sleep -Seconds 1
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'The TestFusion database did not become ready within 90 seconds.'
}

function Invoke-DatabaseSql {
    param([string]$Sql, [string]$User = 'postgres', [string]$Database = 'postgres')
    $result = $Sql | & $psql -X -w -q -t -A -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $state.Port -U $User -d $Database -f -
    if ($LASTEXITCODE -ne 0) { throw 'A PostgreSQL provisioning command failed.' }
    return ($result -join "`n").Trim()
}

function Initialize-Cluster {
    $passwordFile = Join-Path $setupDirectory 'bootstrap.pw'
    New-Item -ItemType Directory -Path $dataDirectory -Force | Out-Null

    if (@(Get-ChildItem -LiteralPath $dataDirectory -Force).Count -gt 0) {
        throw 'An incomplete database cluster exists. No database files were overwritten.'
    }

    Set-PrivateAccess $dataDirectory $installerSid 'Modify'
    try {
        Write-PrivateFile $passwordFile $state.AdminPassword
        Invoke-CheckedCommand 'icacls.exe' @($installDirectory, '/grant:r', ('*{0}:(OI)(CI)RX' -f $installerSid), '/T')
        # initdb starts with a restricted token; grant its user traversal of the shared parent.
        Invoke-CheckedCommand 'icacls.exe' @((Split-Path -Parent $databaseRoot), '/grant:r', ('*{0}:RX' -f $installerSid))
        Invoke-CheckedCommand 'icacls.exe' @($databaseRoot, '/grant:r', ('*{0}:RX' -f $installerSid))
        Invoke-CheckedCommand 'icacls.exe' @($setupDirectory, '/grant:r', ('*{0}:RX' -f $installerSid))
        Invoke-CheckedCommand 'icacls.exe' @($passwordFile, '/grant:r', ('*{0}:R' -f $installerSid))
        Invoke-CheckedCommand $initdb @('-D', $dataDirectory, '-U', 'postgres', '--auth=scram-sha-256', '--encoding=UTF8', '--no-locale', "--pwfile=$passwordFile")

        $serverConfiguration = @"

# TestFusion local database
listen_addresses = '127.0.0.1'
unix_socket_directories = ''
port = $($state.Port)
password_encryption = 'scram-sha-256'
logging_collector = on
log_directory = 'log'
log_filename = 'postgresql-%a.log'
log_rotation_age = '1d'
log_rotation_size = 0
log_truncate_on_rotation = on
"@
        [System.IO.File]::AppendAllText((Join-Path $dataDirectory 'postgresql.conf'), $serverConfiguration + "`n", $utf8)
        $clientConfiguration = @'
host    all           postgres     127.0.0.1/32    scram-sha-256
host    testfusion    testfusion   127.0.0.1/32    scram-sha-256
'@
        [System.IO.File]::WriteAllText((Join-Path $dataDirectory 'pg_hba.conf'), $clientConfiguration + "`n", $utf8)
        Write-PrivateFile $initializedPath 'initialized'
    } finally {
        Remove-Item -LiteralPath $passwordFile -Force -ErrorAction SilentlyContinue
        Set-PrivateAccess $setupDirectory
        Set-PrivateAccess $dataDirectory
        Set-PrivateAccess $databaseRoot
    }
}

function Register-DatabaseService {
    Invoke-CheckedCommand $pgCtl @('register', '-N', $serviceName, '-D', $dataDirectory, '-S', 'demand', '-U', 'NT AUTHORITY\LocalService')
}

function Configure-DatabaseServicePermissions {
    Invoke-CheckedCommand 'sc.exe' @('sidtype', $serviceName, 'unrestricted')
    $serviceSid = ([System.Security.Principal.NTAccount]::new('NT SERVICE', $serviceName)).Translate([System.Security.Principal.SecurityIdentifier]).Value

    Invoke-CheckedCommand 'icacls.exe' @($installDirectory, '/grant:r', ('*{0}:(OI)(CI)RX' -f $serviceSid), '/T')
    Invoke-CheckedCommand 'icacls.exe' @((Split-Path -Parent $databaseRoot), '/grant:r', ('*{0}:RX' -f $serviceSid))
    Invoke-CheckedCommand 'icacls.exe' @($databaseRoot, '/grant:r', ('*{0}:RX' -f $serviceSid))
    Set-PrivateAccess $dataDirectory $serviceSid 'Modify'
    Invoke-CheckedCommand 'icacls.exe' @((Join-Path $dataDirectory '*'), '/reset', '/T', '/Q')

    Invoke-CheckedCommand 'sc.exe' @('description', $serviceName, 'Local PostgreSQL database for TestFusion.')
    Invoke-CheckedCommand 'sc.exe' @('config', $serviceName, 'start=', 'auto')
}

$MigrationBundle = (Resolve-Path -LiteralPath $MigrationBundle).ProviderPath
if (-not (Test-Path -LiteralPath $MigrationBundle -PathType Leaf) -or [System.IO.Path]::GetExtension($MigrationBundle) -ne '.exe') {
    throw 'A prebuilt TestFusion migration bundle is required.'
}

$worker = Get-Service -Name TestFusionWorker -ErrorAction SilentlyContinue
if (($worker -and $worker.Status -ne 'Stopped') -or
    (Get-Process -Name 'TestFusion.Worker', 'TestFusion.Maui' -ErrorAction SilentlyContinue)) {
    throw 'Stop the Worker and close the desktop application before installing or migrating the database.'
}

foreach ($path in @((Split-Path -Parent $databaseRoot), $databaseRoot, $setupDirectory, $dataDirectory,
    (Split-Path -Parent $installDirectory), $installDirectory, $statePath, $initializedPath, $servicePermissionsPath, $privateConfiguration)) {
    Assert-RegularPath $path
}
$existingService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
$stateExists = Test-Path -LiteralPath $statePath -PathType Leaf
if (-not $stateExists -and ($existingService -or (Test-Path -LiteralPath $sharedConfiguration))) {
    throw 'An existing installation was found without managed database state. Its configuration and data were not changed.'
}

New-Item -ItemType Directory -Path $databaseRoot -Force | Out-Null
if (-not $stateExists) { Set-PrivateAccess $databaseRoot }
New-Item -ItemType Directory -Path $setupDirectory -Force | Out-Null
Set-PrivateAccess $setupDirectory

$state = if ($stateExists) { Get-Content -LiteralPath $statePath -Raw -Encoding UTF8 | ConvertFrom-Json } else { $null }
if ($state -and ($state.AdminPassword -notmatch '^[a-f0-9]{64}$' -or
    $state.ApplicationPassword -notmatch '^[a-f0-9]{64}$' -or
    [int]$state.Port -lt 1024 -or [int]$state.Port -gt 65535)) {
    throw 'Managed database state is invalid. No credentials were reset.'
}

if (-not (Test-Path -LiteralPath $installDirectory -PathType Container)) {
    if (-not $PostgresDirectory) { throw 'Supply the bundled PostgreSQL binaries for a new installation.' }
    $source = (Resolve-Path -LiteralPath $PostgresDirectory).ProviderPath
    Assert-Distribution $source
    if ($state -and (Get-PostgresMajor (Join-Path $source 'bin\postgres.exe')) -ne [int]$state.MajorVersion) {
        throw 'The bundled PostgreSQL major version does not match the existing database.'
    }

    $binaryStage = $installDirectory + '.staging-' + [Guid]::NewGuid().ToString('N')
    try {
        New-Item -ItemType Directory -Path $binaryStage -Force | Out-Null
        Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $binaryStage -Recurse -Force
        Assert-Distribution $binaryStage
        Move-Item -LiteralPath $binaryStage -Destination $installDirectory
    } finally {
        if (Test-Path -LiteralPath $binaryStage) {
            Remove-Item -LiteralPath $binaryStage -Recurse -Force
        }
    }
}

Assert-Distribution $installDirectory
$major = Get-PostgresMajor $postgres
if ($major -lt 16) { throw 'Use a supported PostgreSQL binary distribution (version 16 or newer).' }
if ($state -and $major -ne [int]$state.MajorVersion) {
    throw 'A PostgreSQL major-version upgrade requires a separate data migration.'
}
if ($PostgresDirectory) {
    $source = (Resolve-Path -LiteralPath $PostgresDirectory).ProviderPath
    Assert-Distribution $source
    if ((Get-PostgresMajor (Join-Path $source 'bin\postgres.exe')) -ne $major) {
        throw 'A PostgreSQL major-version upgrade requires a separate data migration.'
    }
}

if (-not $state) {
    if ((Test-Path -LiteralPath $dataDirectory) -and @(Get-ChildItem -LiteralPath $dataDirectory -Force).Count -gt 0) {
        throw 'Existing database files were found without state. No database files were overwritten.'
    }

    $state = [pscustomobject]@{
        MajorVersion = $major
        Port = Find-AvailablePort
        AdminPassword = New-Password
        ApplicationPassword = New-Password
    }
    Write-PrivateFile $statePath ($state | ConvertTo-Json)
}

$connectionString = 'Host=127.0.0.1;Port={0};Database=testfusion;Username=testfusion;Password={1};SSL Mode=Disable' -f $state.Port, $state.ApplicationPassword
if (Test-Path -LiteralPath $sharedConfiguration -PathType Leaf) {
    $installed = Get-Content -LiteralPath $sharedConfiguration -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($installed.ConnectionStrings.PostGresConnection -cne $connectionString) {
        throw 'The shared configuration points to a different database. No migrations were applied.'
    }
}

if (-not (Test-Path -LiteralPath $initializedPath -PathType Leaf)) {
    if ($existingService) { throw 'The registered service is missing its initialized database state.' }
    Initialize-Cluster
}

$clusterVersion = (Get-Content -LiteralPath (Join-Path $dataDirectory 'PG_VERSION') -Raw).Trim()
if ($clusterVersion -ne [string]$major) { throw 'The database cluster version does not match the PostgreSQL binaries.' }

if (-not $existingService) { Register-DatabaseService }
Assert-DatabaseService

$service = Get-Service -Name $serviceName
if (-not $existingService -or -not (Test-Path -LiteralPath $servicePermissionsPath -PathType Leaf)) {
    if ($service.Status -ne 'Stopped') { throw 'Stop the database service before repairing its installation permissions.' }
    Configure-DatabaseServicePermissions
    Write-PrivateFile $servicePermissionsPath 'configured'
}
if ($service.Status -eq 'Stopped') {
    Invoke-CheckedCommand 'sc.exe' @('config', $serviceName, 'start=', 'auto')
    Start-Service -Name $serviceName
}

$passFile = Join-Path $setupDirectory 'setup.pgpass'
$environmentNames = @('PGPASSFILE', 'PGPASSWORD', 'PGSERVICE', 'PGSERVICEFILE', 'PGOPTIONS', 'PGHOSTADDR', 'PGSSLMODE', 'PGCONNECT_TIMEOUT', 'TESTFUSION_MIGRATION_CONFIGURATION')
$savedEnvironment = @{}
foreach ($name in $environmentNames) {
    $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}

try {
    Write-PrivateFile $passFile (('127.0.0.1:{0}:postgres:postgres:{1}' -f $state.Port, $state.AdminPassword) + "`n" +
        ('127.0.0.1:{0}:testfusion:testfusion:{1}' -f $state.Port, $state.ApplicationPassword) + "`n")
    $env:PGPASSFILE = $passFile
    $env:PGSSLMODE = 'disable'
    $env:PGCONNECT_TIMEOUT = '5'
    foreach ($name in @('PGPASSWORD', 'PGSERVICE', 'PGSERVICEFILE', 'PGOPTIONS', 'PGHOSTADDR')) {
        [Environment]::SetEnvironmentVariable($name, $null, 'Process')
    }

    Wait-ForDatabase $state.Port
    $actualDirectory = Invoke-DatabaseSql "SELECT current_setting('data_directory');"
    if ([System.IO.Path]::GetFullPath($actualDirectory).TrimEnd('\', '/') -ne $dataDirectory.TrimEnd('\', '/')) {
        throw 'The database server is not the TestFusion cluster. No provisioning commands were applied.'
    }

    $roleExists = Invoke-DatabaseSql "SELECT 1 FROM pg_roles WHERE rolname = 'testfusion';"
    if ($roleExists -ne '1') {
        Invoke-DatabaseSql "CREATE ROLE testfusion LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '$($state.ApplicationPassword)';" | Out-Null
    }

    $safeRole = Invoke-DatabaseSql "SELECT 1 FROM pg_roles WHERE rolname = 'testfusion' AND rolcanlogin AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls);"
    if ($safeRole -ne '1') { throw 'The TestFusion database role has unexpected privileges.' }

    $owner = Invoke-DatabaseSql "SELECT pg_get_userbyid(datdba) FROM pg_database WHERE datname = 'testfusion';"
    if ([string]::IsNullOrWhiteSpace($owner)) {
        Invoke-DatabaseSql 'CREATE DATABASE testfusion OWNER testfusion;' | Out-Null
    } elseif ($owner -ne 'testfusion') {
        throw 'The existing TestFusion database has an unexpected owner.'
    }

    Invoke-DatabaseSql 'SELECT 1;' -User testfusion -Database testfusion | Out-Null

    if (-not [string]::IsNullOrWhiteSpace($owner)) {
        $backupDirectory = Join-Path $setupDirectory 'backups'
        New-Item -ItemType Directory -Path $backupDirectory -Force | Out-Null
        $backupPath = Join-Path $backupDirectory ('testfusion-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N') + '.dump')
        Write-Host 'Backing up the existing database before migration.'
        $pendingBackup = $backupPath + '.partial'
        Invoke-CheckedCommand $pgDump @('-w', '-h', '127.0.0.1', '-p', [string]$state.Port, '-U', 'testfusion', '-d', 'testfusion', '-Fc', '-f', $pendingBackup)
        Move-Item -LiteralPath $pendingBackup -Destination $backupPath
    }

    $configuration = @{
        ConnectionStrings = @{ PostGresConnection = $connectionString }
        InstallationSettings = @{ DatabaseServiceName = $serviceName }
    } | ConvertTo-Json -Depth 4
    Write-PrivateFile $privateConfiguration $configuration

    Write-Host 'Applying TestFusion database migrations.'
    $env:TESTFUSION_MIGRATION_CONFIGURATION = $privateConfiguration
    Invoke-CheckedCommand $MigrationBundle @()

    Write-Host 'The local TestFusion database is ready.'
    Write-Output $privateConfiguration
} finally {
    foreach ($name in $environmentNames) {
        [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name], 'Process')
    }
    Remove-Item -LiteralPath $passFile -Force -ErrorAction SilentlyContinue
}
