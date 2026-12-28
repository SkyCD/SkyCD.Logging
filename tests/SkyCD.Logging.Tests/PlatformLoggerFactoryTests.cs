using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Extensions.Logging;
using SkyCD.Logging.Drivers;
using Xunit;

namespace SkyCD.Logging.Tests;

public sealed class PlatformLoggerFactoryTests
{
    [Fact]
    public void CreateLogger_ReturnsLoggerInstance()
    {
        using var factory = new PlatformLoggerFactory("tests.subsystem");

        var logger = factory.CreateLogger("tests.category");

        Assert.NotNull(logger);
    }

    [Fact]
    public void AddProvider_UsesAddedProviderWhenLogging()
    {
        using var factory = new PlatformLoggerFactory("tests.subsystem");
        using var provider = new CapturingLoggerProvider();
        factory.AddProvider(provider);

        var logger = factory.CreateLogger("tests.category");
        logger.LogInformation("hello");

        var message = Assert.Single(provider.Messages);
        Assert.Equal("hello", message);
    }

    [Fact]
    public void CreateLogger_RedactsDiagnosticsBeforeForwardingThemToProviders()
    {
        using var factory = new PlatformLoggerFactory("tests.subsystem");
        using var provider = new CapturingLoggerProvider();
        factory.AddProvider(provider);

        var logger = factory.CreateLogger("tests.category");
        using var scope = logger.BeginScope("Connecting to https://admin:{Password}@example.test", "scope-secret");
        logger.LogError(new EventId(42, "token=event-secret"), new InvalidOperationException("token=exception-secret"),
            "Request failed with password={Password}", "message-secret");

        Assert.Equal("Connecting to https://admin:***@example.test", Assert.Single(provider.Scopes));
        var entry = Assert.Single(provider.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(42, entry.EventId.Id);
        Assert.Equal("token=***", entry.EventId.Name);
        var expected = "Request failed with password=***" + Environment.NewLine
            + "System.InvalidOperationException: token=***";
        Assert.Equal(expected, Assert.Single(provider.Messages));
        Assert.Equal(expected, entry.State);
        Assert.Null(entry.Exception);
    }

    [Theory]
    [InlineData(LogLevel.Information, false)]
    [InlineData(LogLevel.Debug, true)]
    public void DebugEvents_FollowTheConfiguredMinimum(LogLevel setting, bool expected)
    {
        var previousSetting = PlatformLoggerFactory.DefaultMinimumLevel;
        try
        {
            PlatformLoggerFactory.DefaultMinimumLevel = setting;
            using var factory = new PlatformLoggerFactory("tests.subsystem");
            using var provider = new CapturingLoggerProvider();
            factory.AddProvider(provider);

            var logger = factory.CreateLogger("tests.category");
            logger.LogDebug("detailed progress");
            logger.LogInformation("operation completed");

            Assert.Equal(expected, provider.Messages.Contains("detailed progress"));
            Assert.Contains("operation completed", provider.Messages);
        }
        finally
        {
            PlatformLoggerFactory.DefaultMinimumLevel = previousSetting;
        }
    }

    [Fact]
    public void PlatformDriver_ResolvesExpectedDriverForCurrentPlatform()
    {
        var property =
            typeof(PlatformLoggerFactory).GetProperty("PlatformDriver", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(property);

        var driver = property!.GetValue(null);
        Assert.NotNull(driver);

        var expected = GetExpectedDriverType();
        Assert.IsType(expected, driver);
    }

    [Fact]
    public void ResolveSubsystemName_UsesProvidedSubsystem()
    {
        var method =
            typeof(PlatformLoggerFactory).GetMethod("ResolveSubsystemName",
                BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);

        var result = method!.Invoke(null, ["custom.subsystem"]) as string;

        Assert.Equal("custom.subsystem", result);
    }

    [Fact]
    public void ResolveSubsystemName_ReturnsNonEmptyForNull()
    {
        var method =
            typeof(PlatformLoggerFactory).GetMethod("ResolveSubsystemName",
                BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);

        var result = method!.Invoke(null, [null]) as string;

        Assert.False(string.IsNullOrWhiteSpace(result));
    }

    private static Type GetExpectedDriverType()
    {
        if (OperatingSystem.IsWindows())
        {
            return typeof(WindowsEventLogDriver);
        }

        if (OperatingSystem.IsMacOS() ||
            OperatingSystem.IsIOS() ||
            OperatingSystem.IsTvOS() ||
            OperatingSystem.IsWatchOS())
        {
            return typeof(MacOsUnifiedLogDriver);
        }

        if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
        {
            return typeof(UnixSyslogSocketDriver);
        }

        if (OperatingSystem.IsAndroid())
        {
            return typeof(AndroidLogcatDriver);
        }

        return typeof(NoOpLoggingDriver);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];
        public List<object> Scopes { get; } = [];
        public List<(LogLevel Level, EventId EventId, object? State, Exception? Exception)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName)
        {
            return new CapturingLogger(this);
        }

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(CapturingLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            provider.Scopes.Add(state);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            provider.Messages.Add(formatter(state, exception));
            provider.Entries.Add((logLevel, eventId, state, exception));
        }
    }
}