# SkyCD.Logging

`SkyCD.Logging` provides an `ILoggerFactory` that selects a native logging backend at runtime.

```csharp
using Microsoft.Extensions.Logging;
using SkyCD.Logging;

using var factory = new PlatformLoggerFactory("MyApp");
factory.CreateLogger("Startup").LogInformation("Application started.");
```

If you omit the subsystem, the factory uses the entry assembly name or the application domain's friendly name. The default minimum level is `Information`. The factory also adds the .NET debug provider, which remains available when no native backend matches.

| Platform | Native destination |
| --- | --- |
| Windows | Windows Event Log, using the subsystem as the source name |
| macOS, iOS, tvOS, watchOS | Apple Unified Logging |
| Linux, FreeBSD | Unix syslog socket, when available |
| Android | Logcat in the Android-specific build |

The default build targets .NET 10. Building from source with `-p:EnablePlatformLoggingTfms=true` also enables Android, iOS, and tvOS targets and requires the corresponding .NET workloads.

```sh
dotnet restore SkyCD.Logging.slnx --locked-mode
dotnet test SkyCD.Logging.slnx -c Release --no-restore
dotnet pack src/SkyCD.Logging -c Release --no-build -o artifacts
```

Extracted from [SkyCD](https://github.com/SkyCD/SkyCD/tree/70b8ab1e2638be3f7b30840e54080e529f03c130/src/SkyCD.Logging). Licensed under BSD 2-Clause.
