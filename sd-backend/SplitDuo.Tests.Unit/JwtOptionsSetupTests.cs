using Microsoft.Extensions.Configuration;
using SplitDuo.Core.Options;
using SplitDuo.Core.Options.Setup;
using Xunit;

namespace SplitDuo.Tests.Unit;

// Environment variables are process-wide, so a test that changes them must not overlap
// with any test that reads them.
[CollectionDefinition("Environment variables", DisableParallelization = true)]
public class EnvironmentVariablesCollection;

[Collection("Environment variables")]
public sealed class JwtOptionsSetupTests : IDisposable
{
    private const string IssuerVariable = "SD_JWT_ISSUER";
    private const string AudienceVariable = "SD_JWT_AUDIENCE";
    private const string ExpectedDefault = "SplitDuo";

    private readonly string? _originalIssuer = Environment.GetEnvironmentVariable(IssuerVariable);
    private readonly string? _originalAudience = Environment.GetEnvironmentVariable(AudienceVariable);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(IssuerVariable, _originalIssuer);
        Environment.SetEnvironmentVariable(AudienceVariable, _originalAudience);
    }

    public static TheoryData<string?> BlankValues => [null, "", "   "];

    public static TheoryData<string?, string?> BlankValuePairs =>
        new MatrixTheoryData<string?, string?>([null, "", "   "], [null, "", "   "]);

    [Theory]
    [MemberData(nameof(BlankValuePairs))]
    public void Configure_BlankEnvironmentAndConfiguration_UsesDefault(string? environmentValue, string? configValue)
    {
        SetEnvironment(issuer: environmentValue, audience: environmentValue);

        var options = Configure(issuer: configValue, audience: configValue);

        Assert.Equal(ExpectedDefault, options.Issuer);
        Assert.Equal(ExpectedDefault, options.Audience);
    }

    [Theory]
    [MemberData(nameof(BlankValues))]
    public void Configure_BlankEnvironment_UsesConfiguration(string? environmentValue)
    {
        SetEnvironment(issuer: environmentValue, audience: environmentValue);

        var options = Configure(issuer: "config-issuer", audience: "config-audience");

        Assert.Equal("config-issuer", options.Issuer);
        Assert.Equal("config-audience", options.Audience);
    }

    [Fact]
    public void Configure_ExplicitEnvironment_OverridesConfiguration()
    {
        SetEnvironment(issuer: "env-issuer", audience: "env-audience");

        var options = Configure(issuer: "config-issuer", audience: "config-audience");

        Assert.Equal("env-issuer", options.Issuer);
        Assert.Equal("env-audience", options.Audience);
    }

    // Trimming would change the value inside tokens already issued by such an install.
    [Fact]
    public void Configure_ExplicitValueWithSurroundingSpaces_IsKeptVerbatim()
    {
        SetEnvironment(issuer: " env-issuer ", audience: null);

        var options = Configure(issuer: null, audience: " config-audience ");

        Assert.Equal(" env-issuer ", options.Issuer);
        Assert.Equal(" config-audience ", options.Audience);
    }

    [Fact]
    public void Configure_OnlyIssuerSet_DefaultsAudienceIndependently()
    {
        SetEnvironment(issuer: "env-issuer", audience: "");

        var options = Configure(issuer: "", audience: "");

        Assert.Equal("env-issuer", options.Issuer);
        Assert.Equal(ExpectedDefault, options.Audience);
    }

    private static void SetEnvironment(string? issuer, string? audience)
    {
        Environment.SetEnvironmentVariable(IssuerVariable, issuer);
        Environment.SetEnvironmentVariable(AudienceVariable, audience);
    }

    private static JwtOptions Configure(string? issuer, string? audience)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = issuer,
                ["Jwt:Audience"] = audience,
                ["Jwt:Expires"] = "15",
            })
            .Build();
        var options = new JwtOptions { Issuer = "", Audience = "", Expires = 0 };

        new JwtOptionsSetup(configuration).Configure(options);

        return options;
    }
}
