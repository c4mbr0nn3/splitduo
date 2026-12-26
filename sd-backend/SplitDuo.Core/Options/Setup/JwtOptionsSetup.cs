using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace SplitDuo.Core.Options.Setup;

public class JwtOptionsSetup(IConfiguration configuration) : IConfigureOptions<JwtOptions>
{
    // Issuer and audience are always validated, and a blank value never validates. A default
    // install sets neither, so it needs a value here. Changing it signs out every such install.
    private const string DefaultIssuerAndAudience = "SplitDuo";

    public void Configure(JwtOptions options)
    {
        var opt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>();
        if (opt == null) throw new Exception("JWT options not found");

        options.SecretKey = Environment.GetEnvironmentVariable("SD_JWT_SECRET_KEY") ?? opt.SecretKey;
        options.Issuer = FirstNonBlankOrDefault(Environment.GetEnvironmentVariable("SD_JWT_ISSUER"), opt.Issuer);
        options.Audience = FirstNonBlankOrDefault(Environment.GetEnvironmentVariable("SD_JWT_AUDIENCE"), opt.Audience);
        options.Expires = int.TryParse(Environment.GetEnvironmentVariable("SD_JWT_EXPIRES"), out var expires)
            ? expires
            : opt.Expires;
    }

    // Blank counts as unset because users copy `SD_JWT_ISSUER: ""` into their compose files.
    private static string FirstNonBlankOrDefault(string? environmentValue, string? configValue)
    {
        if (!string.IsNullOrWhiteSpace(environmentValue)) return environmentValue;
        if (!string.IsNullOrWhiteSpace(configValue)) return configValue;
        return DefaultIssuerAndAudience;
    }
}