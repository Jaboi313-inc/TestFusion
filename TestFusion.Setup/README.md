# TestFusion Windows installer

This folder contains the source of the Windows x64 desktop installer. It installs the native MAUI application, the local PostgreSQL database and automatic synchronization. It does not install or run the Web application.

## Build the installer

Use a Windows x64 release workstation with:

- .NET 10 SDK and the Windows MAUI workload (`dotnet workload restore TestFusion.Maui/TestFusion.Maui.csproj`).
- The EF Core 10.0.16 CLI tool (or the matching EF Core version if the project is updated).
- [Inno Setup](https://jrsoftware.org/isinfo.php), version 6.3 or later.
- An extracted, supported [PostgreSQL Windows x64 binary ZIP distribution](https://www.postgresql.org/download/windows/) (major version 16 or newer). Supply the clean distribution, not a running PostgreSQL installation.
- The [Microsoft Visual C++ x64 Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist).
- The [Microsoft Edge for Business x64 stable offline MSI](https://www.microsoft.com/edge/business/download).

Obtain the prerequisite packages from the official sources, verify their versions, signatures or published hashes as appropriate, and check their redistribution terms before distributing the installer. Do not copy developer-specific credentials or configuration into the release source. The build rejects non-placeholder database connection strings, runs non-integration unit tests, publishes both apps with their runtimes, builds a self-contained database migration bundle, and compiles the installer.

From the solution root in PowerShell:

~~~powershell
.\TestFusion.Setup\Build-Installer.ps1 -PostgresDirectory "C:\ReleaseDependencies\pgsql" -VcRedistPath "C:\ReleaseDependencies\vc_redist.x64.exe" -EdgeInstallerPath "C:\ReleaseDependencies\MicrosoftEdgeEnterpriseX64.msi"
~~~

The result is `TestFusion.Setup\publish\TestFusion-Setup-1.0.0-x64.exe`. The version is read from the solution-wide version in `Directory.Build.props`; supply `-Version` only when intentionally overriding it. The build also prints the SHA-256 hash. If Inno Setup is in a nonstandard directory, pass `-InnoCompiler` with the full path to ISCC.exe.

This is a release-development process, not an end-user requirement. The installer does not need the .NET SDK, EF tools, Inno Setup or access to NuGet on the target computer. Code signing of the installer and the final clean-machine Windows tests are release steps.

## Install

On Windows 10 (build 19041 or newer) or Windows 11 x64, run the setup executable from the intended user's normal Windows desktop and accept the administrator prompt. The installer:

1. Installs the Visual C++ runtime and, if missing, machine-wide Microsoft Edge. A required reboot is reported before proceeding; restart and run setup again.
2. Provisions the separate local PostgreSQL service, generates credentials, and migrates the database.
3. Registers the synchronization service, copies the native desktop application and starts automatic synchronization.
4. Creates Start menu and optional desktop shortcuts.

Start TestFusion from the shortcut and enter the CarbonX credentials in Settings. Automatic synchronization is controlled by the existing application setting. No separate login, manual database setup or console Worker process is needed.

The installer uses `%ProgramFiles%\TestFusion` and `%ProgramData%\TestFusion`. The shared connection string, encryption keys, database files and configuration are retained under ProgramData and protected by file permissions. The desktop user is identified from the interactive Windows session, including when a different administrator account approves UAC. The first installer is intended for a single trusted Windows user; an installation run as SYSTEM or from a session without the Windows Explorer shell is not supported.

## Update and uninstall

Close TestFusion before running the new installer. It stops managed automatic synchronization, backs up an existing managed database before migration, preserves settings and credentials, and starts the updated service. Existing PostgreSQL binaries are retained during an update; upgrading PostgreSQL itself (especially a major-version upgrade) is a separate maintenance task. A partial failure does not roll back database migrations: the backup is preserved, the service is stopped if possible, and setup can be rerun after resolving the error.

Uninstall through Windows Settings. The application binaries and both managed services are removed; the database, shared configuration, keys, settings and logs are deliberately retained for reinstallation or recovery. The installer does not uninstall machine-wide Microsoft Edge or the Visual C++ runtime. A reinstallation must use the same PostgreSQL major version as the retained database.

The installer does not adopt a manually configured Worker or an existing unrelated database. It stops with an error if either conflicts with the managed installation.

## Release verification on Windows

Test the actual installer in a clean Windows x64 virtual machine with no SDK, PostgreSQL, or development files. Do not publish before these checks pass:

- [ ] Compile the installer and verify the output is a single executable.
- [ ] Install as a standard user with a different administrator account approving UAC.
- [ ] Verify first launch, settings, database connection and both services after reboot.
- [ ] Fetch reports manually and verify automatic synchronization can be enabled and disabled.
- [ ] Generate a comparison PDF, change languages and test settings import/export.
- [ ] Install a newer build over the first one; confirm reports, CarbonX credentials and settings survive, and a database backup is present.
- [ ] Verify an unrelated PostgreSQL installation and database are untouched.
- [ ] Test a prerequisite restart, an occupied database port and setup failure/retry.
- [ ] Uninstall and verify both services and app binaries are gone while application data remain.
- [ ] Reinstall with the same PostgreSQL major version and verify retained data are restored.

An installer run with the default UAC prompt is not a replacement for these tests. Sign the release executable and record the hash of the final signed file before distributing it.
