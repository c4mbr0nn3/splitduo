using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OtpNet;
using SplitDuo.Api.Features.Authentication.Dto;
using SplitDuo.Api.Features.Common.Dto;
using SplitDuo.Core.Options;

namespace SplitDuo.Tests.Integration;

/// <summary>
/// Covers a default install, where issuer and audience are blank. The shared host and the
/// test scripts both set them to "test", so these tests build their own host without them.
/// </summary>
public class JwtIssuerAudienceTests(SplitDuoApiFactory factory) : IntegrationTest(factory)
{
    private const string IssuerVariable = "SD_JWT_ISSUER";
    private const string AudienceVariable = "SD_JWT_AUDIENCE";

    public static TheoryData<string?> BlankValues => [null, "", "   "];

    public static TheoryData<string?, string?> WrongIssuerOrAudience => new()
    {
        // null keeps the claim of the genuine token
        { "wrong-issuer", null },
        { "", null },
        { null, "wrong-audience" },
        { null, "" },
    };

    #region Blank issuer and audience

    [Theory]
    [MemberData(nameof(BlankValues))]
    public async Task BlankIssuerAndAudience_LoginThenRefresh_TokensAreAccepted(string? blank)
    {
        await using var host = CreateHostWithBlankIssuerAndAudience(blank);
        using var client = host.CreateClient();

        var login = await LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, await GetGroupsStatusAsync(client, login.Token));

        var refreshResponse = await RefreshAsync(client, login.Token, login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshed = await ReadDataAsync<AuthResponseDto>(refreshResponse);
        Assert.Equal(HttpStatusCode.OK, await GetGroupsStatusAsync(client, refreshed.Token));
    }

    [Theory]
    [MemberData(nameof(BlankValues))]
    public async Task BlankIssuerAndAudience_TwoFactorLogin_Completes(string? blank)
    {
        await using var host = CreateHostWithBlankIssuerAndAudience(blank);
        using var client = host.CreateClient();
        // Enrol through the shared host, so a failure here can only come from the 2FA login
        var totp = await EnableTwoFactorAsync();

        var login = await LoginAsync(client);
        var response = await VerifyTwoFactorAsync(client, login.TwoFactorChallengeToken!, totp.ComputeTotp());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var completed = await ReadDataAsync<AuthResponseDto>(response);
        Assert.Equal(HttpStatusCode.OK, await GetGroupsStatusAsync(client, completed.Token));
    }

    #endregion

    #region Wrong issuer or audience is still rejected

    [Theory]
    [MemberData(nameof(WrongIssuerOrAudience))]
    public async Task ConfiguredHost_WrongIssuerOrAudience_Returns401(string? issuer, string? audience)
    {
        var login = await LoginAsync(Client);

        await AssertOnlyGenuineClaimsAreAcceptedAsync(Factory, Client, login.Token, issuer, audience);
    }

    [Theory]
    [MemberData(nameof(WrongIssuerOrAudience))]
    public async Task DefaultHost_WrongIssuerOrAudience_Returns401(string? issuer, string? audience)
    {
        await using var host = CreateHostWithBlankIssuerAndAudience("");
        using var client = host.CreateClient();
        var login = await LoginAsync(client);

        await AssertOnlyGenuineClaimsAreAcceptedAsync(host, client, login.Token, issuer, audience);
    }

    [Theory]
    [MemberData(nameof(WrongIssuerOrAudience))]
    public async Task DefaultHost_RefreshWithWrongIssuerOrAudience_Returns401(string? issuer, string? audience)
    {
        await using var host = CreateHostWithBlankIssuerAndAudience("");
        using var client = host.CreateClient();
        var login = await LoginAsync(client);

        var forged = await RefreshAsync(client, Resign(host, login.Token, issuer, audience), login.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);

        // The same refresh token still works, so only the issuer or audience was refused
        var genuine = await RefreshAsync(client, Resign(host, login.Token), login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, genuine.StatusCode);
    }

    [Theory]
    [MemberData(nameof(WrongIssuerOrAudience))]
    public async Task DefaultHost_TwoFactorWithWrongIssuerOrAudience_Returns401(string? issuer, string? audience)
    {
        await using var host = CreateHostWithBlankIssuerAndAudience("");
        using var client = host.CreateClient();
        var totp = await EnableTwoFactorAsync();
        var challenge = (await LoginAsync(client)).TwoFactorChallengeToken!;

        var forged = await VerifyTwoFactorAsync(client, Resign(host, challenge, issuer, audience), totp.ComputeTotp());
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);

        var genuine = await VerifyTwoFactorAsync(client, Resign(host, challenge), totp.ComputeTotp());
        Assert.Equal(HttpStatusCode.OK, genuine.StatusCode);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Builds a host whose environment variables and configuration are both blank. Options are
    /// cached on first use, so resolving them here lets the process-wide variables be restored
    /// before any other test runs.
    /// </summary>
    private WebApplicationFactory<Program> CreateHostWithBlankIssuerAndAudience(string? blank)
    {
        var originalIssuer = Environment.GetEnvironmentVariable(IssuerVariable);
        var originalAudience = Environment.GetEnvironmentVariable(AudienceVariable);
        try
        {
            Environment.SetEnvironmentVariable(IssuerVariable, blank);
            Environment.SetEnvironmentVariable(AudienceVariable, blank);

            var host = Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Issuer"] = "",
                    ["Jwt:Audience"] = "",
                })));

            var configuration = host.Services.GetRequiredService<IConfiguration>();
            Assert.Equal("", configuration["Jwt:Issuer"]);
            Assert.Equal("", configuration["Jwt:Audience"]);
            _ = host.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
            _ = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
                .Get(JwtBearerDefaults.AuthenticationScheme);

            return host;
        }
        finally
        {
            Environment.SetEnvironmentVariable(IssuerVariable, originalIssuer);
            Environment.SetEnvironmentVariable(AudienceVariable, originalAudience);
        }
    }

    /// <summary>
    /// Checks the forged token against a control signed the same way, which proves that the
    /// 401 comes from the issuer or audience and not from the re-signing.
    /// </summary>
    private static async Task AssertOnlyGenuineClaimsAreAcceptedAsync(
        WebApplicationFactory<Program> host, HttpClient client, string token, string? issuer, string? audience)
    {
        Assert.Equal(HttpStatusCode.OK, await GetGroupsStatusAsync(client, Resign(host, token)));
        Assert.Equal(HttpStatusCode.Unauthorized,
            await GetGroupsStatusAsync(client, Resign(host, token, issuer, audience)));
    }

    /// <summary>
    /// Copies a genuine token, optionally replacing issuer or audience, and signs it with the
    /// real key.
    /// </summary>
    private static string Resign(
        WebApplicationFactory<Program> host, string token, string? issuer = null, string? audience = null)
    {
        var secretKey = host.Services.GetRequiredService<IOptions<JwtOptions>>().Value.SecretKey!;
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.ASCII.GetBytes(secretKey)), SecurityAlgorithms.HmacSha256);
        var payload = new JwtSecurityTokenHandler().ReadJwtToken(token).Payload;

        if (issuer != null) payload[JwtRegisteredClaimNames.Iss] = issuer;
        if (audience != null) payload[JwtRegisteredClaimNames.Aud] = audience;

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(new JwtHeader(credentials), payload));
    }

    private async Task<Totp> EnableTwoFactorAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAuthenticatedClientAsync();

        var initiated = await client.PostAsJsonAsync("/api/v1/2fa/setup/initiate", new { }, ct);
        initiated.EnsureSuccessStatusCode();
        var setup = await ReadDataAsync<TwoFactorSetupDto>(initiated);
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));

        var verified = await client.PostAsJsonAsync("/api/v1/2fa/setup/verify", new { code = totp.ComputeTotp() }, ct);
        verified.EnsureSuccessStatusCode();
        return totp;
    }

    private static async Task<AuthResponseDto> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = "admin@splitduo.local", password = "changeme123" }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return await ReadDataAsync<AuthResponseDto>(response);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string token, string refreshToken) =>
        client.PostAsJsonAsync("/api/v1/auth/refresh", new { token, refreshToken },
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> VerifyTwoFactorAsync(
        HttpClient client, string challengeToken, string code) =>
        client.PostAsJsonAsync("/api/v1/auth/verify-2fa", new { challengeToken, code, codeType = "totp" },
            TestContext.Current.CancellationToken);

    private static async Task<HttpStatusCode> GetGroupsStatusAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/groups");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private static async Task<T> ReadDataAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<T>>(TestContext.Current.CancellationToken);
        return body!.Data!;
    }

    #endregion
}
