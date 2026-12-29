# TestFusion

## About

TestFusion is a local application for collecting, organizing and comparing injector test reports from the CarbonX platform by Carbon Zapp. It provides a configurable report overview, detailed test comparisons and PDF exports. A separate Worker can synchronize reports automatically in the background.

TestFusion is available as an ASP.NET Core web application and as a native Windows desktop application built with .NET MAUI and XAML. Both use the same report processing, database and settings functionality. The desktop application does not require the web application to be running.

TestFusion is intended for local use on a trusted computer and does not have a separate application login. Do not expose it directly to the internet or an untrusted network.

## Features

- Manual and automatic synchronization of CarbonX reports, including synchronization status.
- Filtering, sorting, configurable injector overview and injector selection.
- Comparison of injectors, including color-coded results and test descriptions.
- PDF export of test comparisons and JSON/PDF exports of test description overviews.
- Configurable synchronization intervals, separate manual and automatic report limits, and logging.
- Settings import and export without including CarbonX credentials.
- Database connection error handling and retry.
- Supported languages:
  - English
  - Dutch

## Requirements

### Desktop application (installer)

- Windows 10 (build 19041 or newer) or Windows 11, x64.
- Administrator approval to install the application and its background services.
- Internet access and a valid CarbonX account to fetch reports.

The Windows installer includes the application runtimes, local database, automatic synchronization and browser prerequisites. No .NET SDK, separate PostgreSQL installation or SQL Server is required.

### Running from source

- Windows 10/11.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [PostgreSQL](https://www.postgresql.org/download/) running locally or on a trusted database server.
- [Microsoft Edge](https://www.microsoft.com/edge) for Playwright-based synchronization.
- Internet access and a valid CarbonX account to fetch reports.
- Visual Studio with ASP.NET and web development support (optional).
- .NET MAUI Windows workload when building the desktop application.

## Installation

### Desktop application

The installer is published separately from the source code. Until a Windows setup executable is available in the releases, follow the instructions under **Desktop application from source**.

1. Download the Windows x64 setup executable from the project's [releases](../../releases).
2. Run the installer from your normal Windows desktop and approve the administrator prompt.
3. Open TestFusion from the Start menu or desktop shortcut.
4. Enter your CarbonX credentials and synchronization preferences in **Settings**.

The installer automatically provisions PostgreSQL, applies the database migrations and registers the synchronization service. The web application is not installed with the desktop application.

To update an existing managed installation, close TestFusion and run the new installer. It retains the database, settings, credentials and encryption keys and backs up the database before migration. Uninstalling through Windows Settings removes the application and its managed services. By default, application data is retained for recovery or reinstallation. During interactive uninstallation, you can also choose to permanently delete the local database, backups, settings, credentials, encryption keys and logs.

See [installer build and verification instructions](TestFusion.Setup/README.md) for building the setup executable from source.

### Web application

Download or clone the source code. Open PowerShell in the folder containing `TestFusion.slnx` and run:

```powershell
dotnet build TestFusion.Web/TestFusion.Web.csproj
dotnet dev-certs https --trust
```

Complete the manual database setup below before starting the application.

```powershell
cd TestFusion.Web
dotnet run --launch-profile https
```

Open [https://localhost:7211](https://localhost:7211) in your browser. The HTTPS launch profile binds to localhost.

### Desktop application from source

Use Visual Studio Installer to install the .NET MAUI Windows workload, or restore the workload from the solution root in PowerShell:

```powershell
dotnet workload restore TestFusion.Maui/TestFusion.Maui.csproj
dotnet build TestFusion.slnx
```

Complete the manual database setup and configuration. Open `TestFusion.slnx` in Visual Studio, set `TestFusion.Maui` as the startup project, select **Windows Machine** and start the application.

### Automatic synchronization from source

The optional Worker can run in a separate PowerShell window:

```powershell
cd TestFusion.Worker
dotnet run
```

Run the Web and Worker commands from their respective project folders so they use the same parent folder for encryption keys and logs, while keeping their browser sessions separate. Stop either process with Ctrl+C.

For continuous synchronization without a running console window, the source-based Worker can also be installed as a Windows Service. Complete the manual database setup and save your CarbonX credentials first. Install Microsoft Edge for the machine, stop the console Worker and run the following command from the solution root in 64-bit PowerShell as administrator:

```powershell
.\TestFusion.Worker\Manage-WindowsService.ps1
```

Provide the same PostgreSQL connection string used by Web and Desktop. The script publishes and registers the Worker, protects its configuration, and grants the service access to the shared keys and logs. To update the source-based service, pass `-Action Update`; to remove its service registration, pass `-Action Uninstall`. Configuration, installed files and data are retained by the service management script.

Run only one Worker instance. Do not install a separate source-based service or start a console Worker alongside the managed desktop installation.

## Database setup

### Installed desktop application

No manual database setup is required. The installer uses a dedicated local PostgreSQL service, a separate local port and generated database credentials. It does not modify unrelated PostgreSQL installations.

The database and application data are stored under `%ProgramData%\TestFusion`. Keep this directory private and backed up. Reinstallation must use the same PostgreSQL major version as any retained database; PostgreSQL upgrades are a separate maintenance operation.

### Running from source

1. Install and start PostgreSQL.
2. Create an empty database named `testfusion` and a database user with permission to create and modify tables in it.
3. Open PowerShell in the solution root. Install the Entity Framework Core CLI tool if it is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
```

Use a 10.0.x version matching the project's EF Core version. Update the tool instead if an older version is already installed.

4. Prepare your PostgreSQL connection string:

```text
Host=localhost;Port=5432;Database=testfusion;Username=testfusion;Password=YOUR_PASSWORD
```

Replace the example values with your own and save the connection string in local development user secrets for the projects you intend to run:

```powershell
$connection = Read-Host "PostgreSQL connection string"
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Web
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Worker
dotnet user-secrets set "ConnectionStrings:PostGresConnection" $connection --project TestFusion.Maui
```

5. Apply the existing migrations from the solution root:

```powershell
dotnet ef database update --project TestFusion.Data --startup-project TestFusion.Web --context AppDbContext --connection $connection
Remove-Variable connection
```

Do not create a new initial migration. Back up existing TestFusion databases before applying migrations.

## Configuration

Open **Settings** in the application:

1. Under **CarbonX**, enter your CarbonX email address and password.
2. Under **Synchronization**, set the maximum number of new reports per manual refresh.
3. Select **Enable automatic synchronization** and configure its interval and separate report limit if desired.
4. Save the settings. Use Refresh to fetch reports manually.

A report limit of `0` means all new reports. Disabling automatic synchronization pauses automatic fetching without disabling manual refresh or stopping the service. When running from source, start the separate Worker if automatic synchronization is needed.

General and technical settings can be imported and exported through Settings. CarbonX credentials are excluded from settings backups.

### Technical settings

Access the hidden Debug page using:

- Desktop: **Ctrl+Shift+D**.
- Web: [https://localhost:7211/Debug/Index](https://localhost:7211/Debug/Index).

The Debug page contains diagnostic tools, logs and technical settings such as log retention and slow-operation warning thresholds.

### Data and credentials

The installed desktop application and Worker use the shared configuration, keys and logs under `%ProgramData%\TestFusion`. Database credentials in the shared configuration are protected by Windows file permissions, not encrypted. Keep the directory private.

When running from source, Web, Desktop and Worker must use the same database and shared `DataProtectionKeys` directory in the solution root. Logs are written to the `logs` directory. Back up the encryption keys with the database to retain access to stored CarbonX credentials.

The source `appsettings.json` files contain the CarbonX URLs and base logging configuration. The desktop application loads its embedded configuration and uses development user secrets in Debug builds. Supply `ConnectionStrings__PostGresConnection` through the environment for Release builds from the repository. Development user secrets are not an encrypted vault. Never commit actual credentials, database backups, browser profiles or encryption keys.
