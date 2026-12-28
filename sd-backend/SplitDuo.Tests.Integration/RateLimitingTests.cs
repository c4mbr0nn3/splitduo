// SEC-02 integration tests. These run against a DEDICATED host where the REAL
// production limiter is active (the shared fixture's rate limiter is disabled —
// see the C1 block in SplitDuoApiFactory). They must never share a host with
// LockoutTests/AuthTests sequences. Health requests are rate-limited by the
// named "health" policy (60/min per IP); the limit per account only applies to
// auth actions that take an email.
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SplitDuo.Api.Extensions;
using SplitDuo.Api.Features.Authentication.Filters;

namespace SplitDuo.Tests.Integration;

[Collection("Integration")]
public class RateLimitingTests : IntegrationTest
{
    private readonly WebApplicationFactory<Program> _rlFactory;

    public RateLimitingTests(SplitDuoApiFactory factory) : base(factory)
    {
        // Dedicated host with the real limiter: strip every
        // IConfigureOptions<RateLimiterOptions> (the app's registration AND the
        // fixture's permissive C1 twins), then re-register the production
        // policies verbatim. Trusts X-Forwarded-For so tests can vary the client IP.
        _rlFactory = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(x => x.ServiceType == typeof(IConfigureOptions<RateLimiterOptions>)).ToList())
                services.Remove(d);
            services.AddRateLimiter(o => o.AddRateLimitingPolicies());
            // Removing the fixture's bypass leaves the limiter that the app registers itself
            foreach (var bypass in services.Where(x => x.ServiceType == typeof(AccountRateLimiter) && x.ImplementationInstance != null).ToList())
                services.Remove(bypass);
            services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor);
        }));
    }

    private HttpClient ClientFor(string ip)
    {
        var c = _rlFactory.CreateClient();
        c.DefaultRequestHeaders.Add("X-Forwarded-For", ip);
        return c;
    }

    // These count for the per-account bucket too;
    // nonexistent emails keep tests DB-clean (401s, no lockout writes).
    [Fact]
    public async Task Login_EleventhFromSameIp_Returns429()
    {
        using var client = ClientFor("198.51.100.11");
        for (var i = 0; i < 10; i++)
            AssertLoginNot429(await SendLoginAsync(client, $"rl-ip-test-{i}@nonexistent.test"));

        var eleventh = await SendLoginAsync(client, "rl-ip-test-11@nonexistent.test");
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task Login_429HasRetryAfter60AndEmptyBody()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.21");
        for (var i = 0; i < 10; i++)
            await SendLoginAsync(client, $"rl-retryafter-{i}@nonexistent.test");

        var rejected = await SendLoginAsync(client, "rl-retryafter-11@nonexistent.test");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("60", rejected.Headers.RetryAfter?.ToString());
        var bodyBytes = await rejected.Content.ReadAsByteArrayAsync(ct);
        Assert.Empty(bodyBytes);
    }

    [Fact]
    public async Task Login_TenFromIpA_DoNotBlockIpB()
    {
        for (var i = 0; i < 10; i++)
            await SendLoginAsync(ClientFor("198.51.100.31"), $"rl-isolation-{i}@nonexistent.test");

        // A second IP is not affected by IP A's exhausted bucket
        using var ipB = ClientFor("198.51.100.32");
        var response = await SendLoginAsync(ipB, "rl-isolation-b@nonexistent.test");
        AssertLoginNot429(response);
    }

    [Fact]
    public async Task Login_ManyIpsSameEmail_16thReturns429()
    {
        const string email = "rl-account-test@nonexistent.test";
        for (var i = 0; i < 8; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.100.4{i}"), email));
        for (var i = 0; i < 7; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.100.5{i}"), email));

        // 16th request for the same account (from a different IP, under the per-IP cap)
        var sixteenth = await SendLoginAsync(ClientFor("198.51.100.60"), email);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixteenth.StatusCode);
    }

    [Fact]
    public async Task Login_RejectedPerIp_DoesNotUseUpTheAccountLimit()
    {
        const string email = "rl-order@nonexistent.test";
        using var noisy = ClientFor("198.51.103.1");
        for (var i = 0; i < 20; i++)
            await SendLoginAsync(noisy, email);

        // Only the 10 that passed the limit per IP counted, so 5 of 15 are left
        for (var i = 0; i < 5; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.103.1{i}"), email));
        var sixteenth = await SendLoginAsync(ClientFor("198.51.103.20"), email);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixteenth.StatusCode);
    }

    [Fact]
    public async Task Login_ManyIpsDistinctEmails_NoRateLimit()
    {
        for (var i = 0; i < 12; i++)
        {
            using var client = ClientFor($"198.51.100.7{i}");
            var response = await SendLoginAsync(client, $"rl-distinct-{i}@nonexistent.test");
            AssertLoginNot429(response);
        }
    }

    [Fact]
    public async Task Login_CaseVariantEmails_ShareAccountPartition()
    {
        for (var i = 0; i < 8; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.100.8{i}"), "RL-Case@nonexistent.test"));
        for (var i = 0; i < 7; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.100.9{i}"), "rl-case@NONEXISTENT.TEST"));

        // Case variants of the same address share one account bucket → 16th trips
        var sixteenth = await SendLoginAsync(ClientFor("198.51.100.99"), "Rl-CaSe@nonexistent.test");
        Assert.Equal(HttpStatusCode.TooManyRequests, sixteenth.StatusCode);
    }

    // Whatever the API accepts as a login has to count for the address
    [Theory]
    [InlineData("text/json")]
    [InlineData("application/problem+json")]
    [InlineData("UTF-16")]
    [InlineData("over 16 KB")]
    [InlineData("no Content-Length")]
    [InlineData("Email property")]
    [InlineData("duplicate property")]
    public async Task Login_WrittenDifferently_CountsForTheSameAccount(string format)
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"rl-format-{Guid.NewGuid():N}@nonexistent.test";
        for (var i = 0; i < 15; i++)
            AssertLoginNot429(await SendLoginAsync(ClientFor($"198.51.101.{i}"), email));

        // The same request for another address works, so the API accepts this format
        using var otherBody = LoginBody(format, $"other-{email}");
        var other = await ClientFor("198.51.101.98").PostAsync("/api/v1/auth/login", otherBody, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);

        using var body = LoginBody(format, email);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = body };
        request.Headers.TransferEncodingChunked = format == "no Content-Length";
        var sixteenth = await ClientFor("198.51.101.99").SendAsync(request, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixteenth.StatusCode);
        Assert.Equal("60", sixteenth.Headers.RetryAfter?.ToString());
        Assert.Empty(await sixteenth.Content.ReadAsByteArrayAsync(ct));
    }

    private static HttpContent LoginBody(string format, string email)
    {
        var json = $$"""{"email":"{{email}}","password":"wrong-password"}""";
        return format switch
        {
            "text/json" or "application/problem+json" => new StringContent(json, Encoding.UTF8, format),
            "UTF-16" => new StringContent(json, Encoding.Unicode, "application/json"),
            "over 16 KB" => new StringContent(json + new string(' ', 17_000), Encoding.UTF8, "application/json"),
            "no Content-Length" => new JsonWithoutLength(json),
            "Email property" => new StringContent(
                json.Replace("\"email\"", "\"Email\""), Encoding.UTF8, "application/json"),
            "duplicate property" => new StringContent(
                json.Replace("{", "{\"email\":\"decoy@nonexistent.test\","), Encoding.UTF8, "application/json"),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    private sealed class JsonWithoutLength : HttpContent
    {
        private readonly byte[] _json;

        public JsonWithoutLength(string json)
        {
            _json = Encoding.UTF8.GetBytes(json);
            Headers.ContentType = new("application/json");
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(_json).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task EndpointsThatTakeAnEmail_ShareOneLimitPerAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        const string email = "rl-shared@nonexistent.test";
        const string token = "0000000000000000000000000000000000000000000000000000000000000000";
        Func<HttpClient, Task<HttpResponseMessage>>[] endpoints =
        [
            c => SendLoginAsync(c, email),
            c => c.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email }, ct),
            c => c.GetAsync($"/api/v1/auth/validate-reset-token?email={email}&token={token}", ct),
            c => c.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { email, token, newPassword = "StrongPass1!", confirmPassword = "StrongPass1!" }, ct),
        ];

        for (var i = 0; i < 15; i++)
            AssertLoginNot429(await endpoints[i % endpoints.Length](ClientFor($"198.51.102.{i}")));

        for (var i = 0; i < endpoints.Length; i++)
        {
            var response = await endpoints[i](ClientFor($"198.51.102.{100 + i}"));
            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }

    [Fact]
    public async Task Login_MalformedBody_StillIpLimited()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.101");
        for (var i = 0; i < 10; i++)
        {
            using var content = new StringContent("not-json-at-all", Encoding.UTF8, "application/json");
            var response = await client.PostAsync("/api/v1/auth/login", content, ct);
            AssertLoginNot429(response);
        }

        using var badContent = new StringContent("not-json-at-all", Encoding.UTF8, "application/json");
        var eleventh = await client.PostAsync("/api/v1/auth/login", badContent, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task Refresh_31stFromSameIp_Returns429()
    {
        using var client = ClientFor("198.51.100.111");
        for (var i = 0; i < 30; i++)
        {
            var response = await SendRefreshAsync(client, $"refresh-token-{i}");
            AssertLoginNot429(response);
        }

        var thirtyFirst = await SendRefreshAsync(client, "one-more-token");
        Assert.Equal(HttpStatusCode.TooManyRequests, thirtyFirst.StatusCode);
    }

    [Fact]
    public async Task Refresh_429DoesNotAffectLoginPolicy()
    {
        using var client = ClientFor("198.51.100.121");
        for (var i = 0; i < 31; i++)
            await SendRefreshAsync(client, $"refresh-token-{i}");

        // The "auth" policy is independent — login from the same IP is not rejected
        var login = await SendLoginAsync(client, "rl-refresh-login@nonexistent.test");
        AssertLoginNot429(login);
    }

    [Fact]
    public async Task ForgotPassword_11thFromSameIp_429()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.131");
        for (var i = 0; i < 10; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/forgot-password",
                new { email = $"rl-forgot-{i}@nonexistent.test" }, ct);
            AssertLoginNot429(response);
        }

        var eleventh = await client.PostAsJsonAsync("/api/v1/auth/forgot-password",
            new { email = "rl-forgot-11@nonexistent.test" }, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task ValidateResetToken_11thFromSameIp_429()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.141");
        for (var i = 0; i < 10; i++)
        {
            var response = await client.GetAsync(
                $"/api/v1/auth/validate-reset-token?email=rl-validate-{i}@nonexistent.test&token=0000000000000000000000000000000000000000000000000000000000000000", ct);
            AssertLoginNot429(response);
        }

        var eleventh = await client.GetAsync(
            "/api/v1/auth/validate-reset-token?email=rl-validate-11@nonexistent.test&token=0000000000000000000000000000000000000000000000000000000000000000", ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_11thFromSameIp_429()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.151");
        for (var i = 0; i < 10; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
            {
                email = $"rl-reset-{i}@nonexistent.test",
                token = "0000000000000000000000000000000000000000000000000000000000000000",
                newPassword = "Not-A-Real-Password-1!",
            }, ct);
            AssertLoginNot429(response);
        }

        var eleventh = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email = "rl-reset-11@nonexistent.test",
            token = "0000000000000000000000000000000000000000000000000000000000000000",
            newPassword = "Not-A-Real-Password-1!",
        }, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task Health_SixtyFirstFromSameIp_Returns429WithRetryAfter()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.171");
        for (var i = 0; i < 60; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", ct)).StatusCode);

        var rejected = await client.GetAsync("/health", ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("60", rejected.Headers.RetryAfter?.ToString());
    }

    [Fact]
    public async Task HealthLive_IsNotRateLimited()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = ClientFor("198.51.100.172");
        for (var i = 0; i < 100; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", ct)).StatusCode);
    }

    private static async Task<HttpResponseMessage> SendLoginAsync(HttpClient client, string email)
    {
        using var content = JsonContent.Create(new { email, password = "definitely-not-the-password" });
        return await client.PostAsync("/api/v1/auth/login", content);
    }

    private static async Task<HttpResponseMessage> SendRefreshAsync(HttpClient client, string token)
    {
        using var content = JsonContent.Create(new { token, refreshToken = token });
        return await client.PostAsync("/api/v1/auth/refresh", content);
    }

    private static void AssertLoginNot429(HttpResponseMessage response)
        => Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
}