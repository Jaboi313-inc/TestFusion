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

### Desktop application (under development)

Install the .NET MAUI development workload using Visual Studio Installer or run the workload installation command below. To build the complete solution, use:

```powershell
dotnet workload install maui-windows
dotnet build TestFusion.slnx
```

Open `TestFusion.slnx` in Visual Studio, set `TestFusion.Maui` as the startup project, select **Windows Machine**, and start debugging after completing the database setup and configuration below.

The desktop application uses the shared Core, Data and Services projects and does not require the web application to be running. Report, analysis, settings and debug pages are not implemented yet.

## Database setup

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

The `appsettings.json` files contain the CarbonX URLs and base logging configuration. For the standard local setup, these do not need to be changed. The desktop application loads its embedded configuration and uses development user secrets in Debug builds. For Release builds of the desktop application, supply the database connection string through the `ConnectionStrings__PostGresConnection` environment variable.

### Desktop application

When the desktop application runs from the repository, it locates the shared `DataProtectionKeys` directory automatically. When running outside the repository, set the absolute shared directory path using the `StorageSettings__DataProtectionKeysPath` environment variable or the `StorageSettings:DataProtectionKeysPath` development user secret in Debug builds.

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
