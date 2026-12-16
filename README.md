[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Logging?style=flat-square&label=license&color=blue&logo=opensourceinitiative&logoColor=white)](https://github.com/SkyCD/SkyCD.Logging/blob/main/LICENSE)
[![Release](https://img.shields.io/github/v/tag/SkyCD/SkyCD.Logging?style=flat-square&sort=semver&logo=github&logoColor=white&label=release&color=brightgreen)](https://github.com/SkyCD/SkyCD.Logging/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Logging/package.yml?style=flat-square&branch=main&logo=github&logoColor=white&label=build)](https://github.com/SkyCD/SkyCD.Logging/actions/workflows/package.yml?branch=main)
[![NuGet downloads](https://img.shields.io/nuget/dt/SkyCD.Logging?style=flat-square&logo=nuget&logoColor=white&label=NuGet%20downloads)](https://www.nuget.org/packages/SkyCD.Logging)
[![.NET](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FSkyCD%2FSkyCD.Logging%2Fmain%2Fsrc%2FSkyCD.Logging%2FSkyCD.Logging.csproj&query=%2F%2FTargetFramework%5B1%5D&label=.NET&color=512BD4&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/core/versions/)

# SkyCD.Logging

SkyCD.Logging sends an application's log messages to the log the operating system already keeps. A Windows program writes into the event log that Event Viewer reads, a Mac or iPhone app writes into Apple's unified log, a Linux or FreeBSD program writes into syslog, and an Android build writes into logcat. Someone helping a user therefore opens the tool that came with the system instead of hunting for a file the program left behind.

## Why this library?

An application that uses this package writes no log file and configures no sink. Messages go to the log the operating
system already keeps, and whoever helps a user reads them with the tool that came with the system. The entry point is an
ordinary `ILoggerFactory`, so code that already logs through [`Microsoft.Extensions.Logging`](https://github.com/dotnet/extensions)
keeps working and `AddProvider` still takes a provider of your own next to the platform one. The only dependencies are
those abstractions: the project references no application, no plugin SDK and no UI framework
(`src/SkyCD.Logging/SkyCD.Logging.csproj`).

## Installation

### From the SkyCD NuGet feed

The `publish` job in `.github/workflows/package.yml` pushes tagged builds to the SkyCD GitHub Packages feed. GitHub Packages needs a token with the `read:packages` scope even for public packages, so pass one as the password, for example a fine-grained personal access token limited to the SkyCD organization. Add a `packageSourceMapping` section when you keep nuget.org and the SkyCD feed side by side, so the token only goes to `nuget.pkg.github.com`.

```powershell
dotnet nuget add source https://nuget.pkg.github.com/SkyCD/index.json --name skycd
dotnet add package SkyCD.Logging --version 0.1.0-alpha.1
```

### From source

```sh
git clone https://github.com/SkyCD/SkyCD.Logging.git
cd SkyCD.Logging
dotnet restore SkyCD.Logging.slnx --locked-mode
dotnet pack src/SkyCD.Logging -c Release -o artifacts
```

Add `artifacts` as a local package source, then reference `SkyCD.Logging`. Passing `-p:EnablePlatformLoggingTfms=true` also builds the Android, iOS and tvOS target frameworks and needs the `android`, `ios` and `tvos` .NET workloads installed.

## Usage

The one entry point is `PlatformLoggerFactory`, which implements `Microsoft.Extensions.Logging.ILoggerFactory`.

```csharp
using Microsoft.Extensions.Logging;
using SkyCD.Logging;

using var factory = new PlatformLoggerFactory("MyApp");
factory.CreateLogger("Startup").LogInformation("Application started.");
```

Omit the subsystem and the factory uses the entry assembly name, falling back to
`AppDomain.CurrentDomain.FriendlyName` (`src/SkyCD.Logging/PlatformLoggerFactory.cs:60`). The minimum level is a static setting that the constructor reads, so set it before you build the factory:

```csharp
PlatformLoggerFactory.DefaultMinimumLevel = LogLevel.Debug;

using var factory = new PlatformLoggerFactory();
ILogger logger = factory.CreateLogger("Startup");
logger.LogDebug("Reading configuration from {Path}", "/etc/myapp/config.json");
```

`AddProvider` registers your own `ILoggerProvider` next to the platform one, which is how the tests capture output (`tests/SkyCD.Logging.Tests/PlatformLoggerFactoryTests.cs:23`):

```csharp
using var factory = new PlatformLoggerFactory("MyApp");
factory.AddProvider(provider);    // provider: any ILoggerProvider
factory.CreateLogger("Startup").LogInformation("Application started.");
```

| Platform | Native destination |
| --- | --- |
| Windows | Windows Event Log, `Application` log, subsystem as the source name |
| macOS, iOS, tvOS, watchOS | Apple Unified Logging |
| Linux, FreeBSD | Unix syslog socket, when available |
| Android | Logcat in the Android-specific build |

`CreateLogger` never returns null and delegates to the inner `LoggerFactory`, which `Dispose` disposes along with the platform provider. `DefaultMinimumLevel` defaults to `LogLevel.Information` and is process-wide, so it affects every factory built afterwards. The factory asks the four internal drivers (`WindowsEventLogDriver`, `MacOsUnifiedLogDriver`,
`UnixSyslogSocketDriver`, `AndroidLogcatDriver`) in turn, caches the first match in a static field, and falls back to
`NoOpLoggingDriver` (`src/SkyCD.Logging/PlatformLoggerFactory.cs:27`). The factory always adds the .NET debug provider, which is all that remains when no driver matches. The platform loggers compose category, event id and message into one line, append the exception text, return null from `BeginScope`, and skip `LogLevel.None`. On Linux and FreeBSD the line goes to the first existing socket of `/dev/log` and `/var/run/log`; a missing socket or a `SocketException` drops the message rather than throwing. On Android the interop call writes only in a build compiled for the Android target framework. On Apple platforms the provider creates an `os_log` handle from the subsystem and category, but the logger currently writes the composed line to standard error (`src/SkyCD.Logging/Logger/MacOsLogLogger.cs:42`).

## Testing & Quality

`.github/workflows/package.yml` ("Build logging package") runs one `package` job on `ubuntu-latest` for pushes to `main`, for tags matching `v*`, and for every pull request, in this order:

```sh
dotnet restore SkyCD.Logging.slnx --locked-mode
dotnet format SkyCD.Logging.slnx --verify-no-changes --no-restore --verbosity minimal
dotnet test SkyCD.Logging.slnx -c Release --no-restore
dotnet pack src/SkyCD.Logging -c Release --no-build -o artifacts
```

On a tag the job also verifies that the tag matches the package version with
`test "$GITHUB_REF_NAME" = "v$(dotnet msbuild src/SkyCD.Logging -getProperty:PackageVersion)"`, uploads the `.nupkg`, and the `publish` job pushes it to the SkyCD GitHub Packages feed with `--skip-duplicate`.

`actions/setup-dotnet@v6` installs the .NET SDK version the workflow pins, and `global.json` fixes that version with `rollForward: latestFeature` and no prerelease. CI builds the default target only, so the mobile targets behind `-p:EnablePlatformLoggingTfms=true` stay out of the run. `tests/SkyCD.Logging.Tests` uses xUnit 2.9.3, `Microsoft.NET.Test.Sdk` 18.11.0 and `coverlet.collector` 10.1.0, and holds twelve `[Fact]` cases plus one `[Theory]` with two `[InlineData]` rows: logger creation, provider capture, minimum-level filtering, driver selection, subsystem resolution, category-type resolution, and the platform-name constants. `Directory.Build.props` sets `RestorePackagesWithLockFile`, the library and the test project each commit a `packages.lock.json`, and `NuGet.Config` clears the source list before adding nuget.org, which is what makes the locked restore above reproducible. In `src/SkyCD.Logging/SkyCD.Logging.csproj`, `Nullable` is enabled, `ImplicitUsings` is disabled, `InternalsVisibleTo` names `SkyCD.Logging.Tests`, the four Microsoft.Extensions.Logging packages are pinned to `11.0.0`, and [`System.Text.Json`](https://github.com/dotnet/runtime) is pinned to `11.0.1` as the project's override for the transitive version affected by CVE-2026-128145. No analysis level or `TreatWarningsAsErrors` is set, so style comes from `.editorconfig` and `dotnet format`. This repository has no license, SBOM or native-asset gate; the dependency license gate is the one linked under [Contributing](#contributing).

## Contributing

- Report a bug at <https://github.com/SkyCD/SkyCD.Logging/issues/new> with the package version, the operating system, and a minimal repro. App-level symptoms belong in [SkyCD/SkyCD](https://github.com/SkyCD/SkyCD/issues).
- Before you fix something, open an issue if none covers it, then branch from `main` as `<issue-number>-<short-slug>`, one issue per branch.
- Commit messages begin with the issue number in brackets, for example `[42] Fall back to stderr when the syslog socket is closed`.
- Pull requests target `main`, start with `Fixes #<issue-number>: <issue title>`, and list the local commands from [Testing & Quality](#testing--quality) that you ran.
- Run `dotnet format SkyCD.Logging.slnx --verify-no-changes` before you commit; CI rejects a dirty diff.
- A new NuGet dependency must pass the SkyCD license gate, which rejects GPL, LGPL, AGPL, SSPL-1.0 and CC-BY-NC: <https://github.com/SkyCD/SkyCD/blob/main/docs/legal/dependency-policy.md>.
- `README.md` is packed into the `.nupkg` as the package readme (`src/SkyCD.Logging/SkyCD.Logging.csproj:3`), so documentation edits reach the feed page too.

The library is licensed under the BSD 2-Clause license in [LICENSE](LICENSE), which the package declares through `PackageLicenseExpression`.

## Third-party licenses

| Component | Role here | License | Upstream |
| --- | --- | --- | --- |
| [Microsoft.Extensions.Logging](https://github.com/dotnet/extensions) | the `ILoggerFactory`, `ILogger` and `LoggerFactory` types the code is written against | MIT | dotnet/extensions |
| [Microsoft.Extensions.Logging.Debug](https://github.com/dotnet/extensions), [Microsoft.Extensions.Logging.EventLog](https://github.com/dotnet/extensions), [Microsoft.Extensions.Logging.Console](https://github.com/dotnet/extensions) | the debug provider every factory adds, the event-log provider Windows adds, and a console provider reference the factory does not attach | MIT | dotnet/extensions |
| [System.Text.Json](https://github.com/dotnet/runtime) | a direct reference standing in for the copy the console provider resolves transitively | MIT | dotnet/runtime |

Each MIT string was read from the `LICENSE` file in the upstream repository itself: `dotnet/extensions`
for the logging packages and `dotnet/runtime` for the JSON one. The base .NET types need no row, and the
test packages named under [Testing & Quality](#testing--quality) are not shipped, so they get no row
either. This repository has no `THIRD-PARTY-NOTICES` file, bundles no artwork, and carries no native code.
