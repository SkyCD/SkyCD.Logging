using System.Linq;
using Microsoft.Security.Utilities;
using Xunit;

namespace SkyCD.Logging.Tests;

public sealed class DiagnosticSecretMaskerTests
{
    [Theory]
    [InlineData("Connecting to https://admin:sample-password@example.test/catalog",
        "Connecting to https://admin:***@example.test/catalog")]
    [InlineData("Server=db;User Id=root;Password=sample-password;", "Server=db;User Id=root;Password=***;")]
    [InlineData("API failed with {\"apiKey\": \"sample-token\"}", "API failed with {\"apiKey\": \"***\"}")]
    [InlineData("Could not read /catalog/photos.json (access denied).",
        "Could not read /catalog/photos.json (access denied).")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Sanitize_MasksCredentialsAndPreservesOtherText(string? input, string expected)
    {
        Assert.Equal(expected, DiagnosticSecretMasker.Sanitize(input));
    }

    [Fact]
    public void Sanitize_MasksKnownSecurityKey()
    {
        var sample = new SecretScanningSampleToken().GenerateTruePositiveExamples().First();

        Assert.Equal("Found +++ in response.", DiagnosticSecretMasker.Sanitize($"Found {sample} in response."));
    }
}
