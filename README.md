# TestFusion

## About

TestFusion is a local application for collecting, organizing and comparing injector test reports from the CarbonX platform by Carbon Zapp. It provides a configurable report overview, detailed test comparisons and PDF exports. A separate Worker can synchronize reports automatically in the background.

The web application and Worker are available in the web preview. A native Windows desktop application built with .NET MAUI and XAML is under development. The desktop project currently contains only the initial application structure. TestFusion is intended for local use on a trusted computer and does not have a separate application login. Do not expose it directly to the internet or an untrusted network.

## Features

- Manual and automatic synchronization of CarbonX reports.
- Filtering, sorting and configurable injector overview.
- Comparison of injectors, including color-coded results and test descriptions.
- PDF export of test comparisons and JSON/PDF exports of test description overviews.
- Configurable synchronization intervals, separate manual and automatic report limits, and logging.
- Supported languages:
  - English
  - Dutch

## Requirements

- Windows 10/11.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [PostgreSQL](https://www.postgresql.org/download/) running locally or on a trusted database server.
- [Microsoft Edge](https://www.microsoft.com/edge) for the Playwright-based synchronization.
- Internet access and a valid CarbonX account to fetch reports.
- Visual Studio with ASP.NET and web development support (optional).

## Installation

Download and extract the source code or clone the repository. Open PowerShell in the folder containing `TestFusion.slnx`.

### Web application and Worker

Build the Web and Worker projects separately if you do not have the MAUI workload installed:

```powershell
dotnet build TestFusion.Web/TestFusion.Web.csproj
dotnet build TestFusion.Worker/TestFusion.Worker.csproj
dotnet dev-certs https --trust
```

Complete the database setup and configuration below before starting the application.

To start the web application:

```powershell
cd TestFusion.Web
dotnet run --launch-profile https
```

Open [https://localhost:7211](https://localhost:7211) in your browser. The HTTPS launch profile binds to localhost.

After entering your CarbonX credentials in the application, the optional Worker can be started in a second PowerShell window:

```powershell
cd TestFusion.Worker
dotnet run
```

Run the Web and Worker commands from their respective project folders so they use the same parent folder for encryption keys and logs, while keeping their browser sessions separate. Stop either process with Ctrl+C.

### Worker as a Windows Service (optional)

For continuous automatic synchronization, install the Worker as a Windows Service instead of running `dotnet run`. The service starts automatically after Windows starts and runs without the Web or Desktop application being open.

Complete the database setup and save your CarbonX credentials first. Microsoft Edge must be installed for the machine, not just for your Windows user. The service is published with its own .NET runtime. The SDK is required only when publishing from source.

Stop any console Worker, open PowerShell **as administrator** in the solution root and run:

```powershell
.\TestFusion.Worker\Manage-WindowsService.ps1
```

Enter the same PostgreSQL connection string used by Web and Desktop when prompted. The script publishes the Worker into `%ProgramFiles%\TestFusion\Worker`, registers the `TestFusionWorker` service under the Local Service account, grants its service identity access to the shared keys and logs, and starts it. Its connection string is stored in the access-restricted `appsettings.Production.json` in the installation directory, outside the repository. This file is not an encrypted vault.

For development from source, the default keys and logs directories are the `DataProtectionKeys` and `logs` directories in the solution root. Keep the checkout and those directories available to the service. When using different shared locations, supply their absolute paths with `-DataProtectionKeysPath` and `-LogDirectory` during the initial installation. The service has its own browser session under `%ProgramData%\TestFusion\Worker\playwright-session`.

Manage the service from an elevated PowerShell window:

```powershell
Get-Service TestFusionWorker
Stop-Service TestFusionWorker
Start-Service TestFusionWorker
Restart-Service TestFusionWorker
```

To update the service after changing the source code, run:

```powershell
.\TestFusion.Worker\Manage-WindowsService.ps1 -Action Update
```

The existing service configuration and data are preserved. To remove the service registration:

```powershell
.\TestFusion.Worker\Manage-WindowsService.ps1 -Action Uninstall
```

Uninstalling retains the installed files (including the connection string), browser session, database, keys and logs. Remove the installation and service browser directories manually if they are no longer needed. Back up the shared data before deleting anything.

For a future standalone desktop installer, publish the Worker as a self-contained executable and include the complete publish directory (including Playwright files). The installer can provision a shared configuration and register the service without an SDK or user input:

```powershell
.\Manage-WindowsService.ps1 -PublishedDirectory $publishedWorker -UseSharedConfiguration -ConfigurationFile $privateDatabaseConfig -DesktopUserSid $desktopUserSid -NoStart
```

These parameters are supplied by the installer, not the end user. The private input JSON must contain `ConnectionStrings:PostGresConnection`. The user SID must identify the intended desktop user, including when setup runs under a different elevated account. Setup creates the persistent file `%ProgramData%\TestFusion\installation.json` and the shared `DataProtectionKeys` and `logs` subdirectories there. The desktop user and the Worker service get read access to the configuration and access to their shared storage. The Worker retains its separate browser session.

The shared configuration contains the database connection string and storage paths; it is protected by Windows file permissions, not encrypted. Setup must protect and remove its temporary input file, provision the database using the managed database steps below (or an existing database), and start the service after the application is ready. To reuse an already provisioned shared configuration for a new service installation, omit `-ConfigurationFile` and `-DesktopUserSid`. Updates use `-Action Update -PublishedDirectory ...` without replacing the configuration. Development installations without `-UseSharedConfiguration` continue using their existing private configuration. This is the installation mechanism, not a finished desktop installer.

The **Enable automatic synchronization** setting still controls whether the running service fetches reports. Disabling it pauses fetching without stopping the service. Manual refresh remains available. Run only one Worker instance; do not start a console Worker while the Windows Service is running.

### Desktop application (under development)

Install the .NET MAUI development workload using Visual Studio Installer or run the workload installation command below. To build the complete solution, use:

```powershell
dotnet workload install maui-windows
dotnet build TestFusion.slnx
```

Open `TestFusion.slnx` in Visual Studio, set `TestFusion.Maui` as the startup project, select **Windows Machine**, and start debugging after completing the database setup and configuration below.

The desktop application uses the shared Core, Data and Services projects and does not require the web application to be running. Report, analysis, settings and debug pages are not implemented yet.

## Database setup

### Managed database (installer preparation)

The future Windows desktop installer will ship the official PostgreSQL Windows binary distribution, a self-contained EF Core migration bundle and the application files. The managed database uses its own `TestFusionPostgreSQL` Windows Service, a separate local port (starting at 55432), SCRAM password authentication and the `%ProgramData%\TestFusion\PostgreSQL` directory. It does not modify existing PostgreSQL installations.

For release development, download the supported Windows binary ZIP from the [PostgreSQL download page](https://www.postgresql.org/download/windows/) and verify its integrity before bundling it. Extract the complete distribution, including `bin`, `lib` and `share`. The final installer must include any required native runtime prerequisites for that distribution.

Build the migration bundle on the development machine with the existing .NET SDK and EF CLI:

```powershell
.\TestFusion.Setup\Build-DatabaseBundle.ps1
```

The installer must close the desktop application and stop the Worker before making database changes. From an elevated PowerShell process, it can then use:

```powershell
$privateDatabaseConfig = & .\TestFusion.Setup\Initialize-Database.ps1 `
    -PostgresDirectory $postgresPayload `
    -MigrationBundle ".\TestFusion.Setup\publish\TestFusion.DatabaseMigrations.exe"

.\TestFusion.Worker\Manage-WindowsService.ps1 `
    -PublishedDirectory $publishedWorker `
    -UseSharedConfiguration `
    -ConfigurationFile $privateDatabaseConfig `
    -DesktopUserSid $desktopUserSid `
    -NoStart
```

The installer supplies the PostgreSQL and Worker payload paths and the intended desktop user's SID. The database script creates the database service, generates separate administrator and application credentials, creates the application database, verifies its identity and applies existing migrations. It returns the path of a protected temporary input file for Worker registration. The installer removes that file after the shared configuration is created and starts the Worker when setup is complete. The Worker service then depends on the local database service.

A repeated database initialization uses the existing database and credentials, retains the installed PostgreSQL binaries and saves a backup under `%ProgramData%\TestFusion\PostgreSQL\setup\backups` before applying migrations. Do not pass a new private configuration file when updating an existing Worker. The setup state and backups remain administrator-only and should be retained; they contain credentials or database contents. They are protected by Windows permissions, not encrypted. PostgreSQL binary upgrades, restoring backups, removing the database service and the final graphical installer are separate deployment steps.

### Manual database setup (development)


1. Install and start PostgreSQL.
2. Create an empty database named `testfusion` and a database user with permission to create and modify tables in it.
3. Return to the solution root in PowerShell. Install the Entity Framework Core CLI tool if it is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
```

Use a 10.0.x version of the tool matching the project's EF Core version. If the tool is already installed on an older version, update it instead.

4. Prepare your PostgreSQL connection string. Replace the example host, port, database, username and password with your own values:

```text
Host=localhost;Port=5432;Database=testfusion;Username=testfusion;Password=YOUR_PASSWORD
```

Enter your actual connection string at the prompt below. Store it in the local development user secrets for the projects you intend to run:

```powershell
$connection = Read-Host "PostgreSQL connection string"
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Web
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Worker
```

For desktop development, also run:

```powershell
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Maui
```

5. Apply the existing migrations from the solution root:

```powershell
dotnet ef database update --project TestFusion.Data --startup-project TestFusion.Web --context AppDbContext --connection $connection
Remove-Variable connection
```

Do not create a new initial migration. The existing migrations also update previously installed TestFusion databases. Back up an existing database before upgrading it.

## Configuration

Web, Worker and Desktop must use the same PostgreSQL database. The commands above store the connection string outside the repository. .NET user secrets are for local development and are not an encrypted vault. Never commit actual credentials, database backups, browser profiles or encryption keys.

The `appsettings.json` files contain the CarbonX URLs and base logging configuration. For the standard local setup, these do not need to be changed. The desktop application loads its embedded configuration and uses development user secrets in Debug builds. For Release builds from the repository, supply the database connection string through the `ConnectionStrings__PostGresConnection` environment variable.

### Desktop application

When the desktop application runs from the repository, it locates the shared `DataProtectionKeys` directory automatically and does not load the installed configuration. Outside the repository, the desktop application uses `%ProgramData%\TestFusion\installation.json` when present. Its database and storage settings take precedence over development secrets and environment variables, so the installed Worker and desktop app use the same database, keys and logs. A standalone desktop build without this file still requires an explicitly configured database and shared keys directory.

The desktop application does not currently fetch reports, start the Worker, open a database connection on startup or apply migrations automatically. Automatic synchronization remains the responsibility of the separate Worker.

### Web application and Worker

In the web application, open **Settings**:

1. Under **CarbonX**, enter your CarbonX email address and password and save the settings.
2. Under **Synchronization**, set the maximum number of new reports for a manual refresh.
3. Select **Enable automatic synchronization** if you want the Worker to fetch reports automatically. Set its fetch interval and its separate maximum number of new reports per synchronization.
4. Save the settings. Use the Refresh button to fetch reports manually, or start the Worker for automatic synchronization.

A report limit of `0` means all new reports. Disabling the Worker pauses automatic synchronization without preventing manual refreshes. The settings do not start a stopped Worker process.

Web, Worker and Desktop share the `DataProtectionKeys` directory in the solution root to encrypt and decrypt CarbonX credentials. Keep that directory private and back it up with the database if you need to restore the saved credentials. Losing these keys can make previously saved credentials unreadable.

Technical options such as log retention and slow-operation warning thresholds are available on the Debug page.

The Debug page can be accessed by navigating directly to [https://localhost:7211/Debug](https://localhost:7211/Debug) while the web application is running.

Logs are written to the `logs` directory.
