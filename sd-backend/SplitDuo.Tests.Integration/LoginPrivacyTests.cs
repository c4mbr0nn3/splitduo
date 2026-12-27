using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SplitDuo.Api.Features.Authentication.Services;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Tests.Integration.Support;

namespace SplitDuo.Tests.Integration;

/// <summary>
/// Someone calling the login endpoint directly must not learn whether an email has an
/// account. The cases are compared with each other, so a new difference fails here
/// whatever the text says.
/// </summary>
public class LoginPrivacyTests : IntegrationTest
{
    public LoginPrivacyTests(SplitDuoApiFactory factory) : base(factory) { }

    private const string UnknownEmail = "nobody@nowhere.test";
    private const string KnownEmail = "known@localhost";
    private const string LockedEmail = "locked@localhost";
    private const string CorrectPassword = "OldPass123!";
    private const string WrongPassword = "wrong-password";

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password },
            TestContext.Current.CancellationToken);

    private static async Task<(HttpStatusCode Status, string Headers, string Body)> ReadAsync(
        HttpResponseMessage response) =>
        (response.StatusCode,
            string.Join("\n", response.Headers.Concat(response.Content.Headers)
                .Select(h => $"{h.Key}: {string.Join(",", h.Value)}").Order()),
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    private async Task SeedLockedUserAsync()
    {
        await TestDbSeeder.SeedUserAsync(Factory.Services, LockedEmail, CorrectPassword);
        for (var i = 0; i < 5; i++)
            await LoginAsync(Client, LockedEmail, WrongPassword);
    }

    [Fact]
    public async Task Login_UnknownWrongPasswordAndLocked_AnswerExactlyTheSame()
    {
        await TestDbSeeder.SeedUserAsync(Factory.Services, KnownEmail, CorrectPassword);
        await SeedLockedUserAsync();

        var unknown = await ReadAsync(await LoginAsync(Client, UnknownEmail, WrongPassword));
        var wrongPassword = await ReadAsync(await LoginAsync(Client, KnownEmail, WrongPassword));
        var lockedWrong = await ReadAsync(await LoginAsync(Client, LockedEmail, WrongPassword));
        var lockedCorrect = await ReadAsync(await LoginAsync(Client, LockedEmail, CorrectPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.Status);
        Assert.Equal(unknown, wrongPassword);
        Assert.Equal(unknown, lockedWrong);
        Assert.Equal(unknown, lockedCorrect);
    }

    [Fact]
    public async Task Login_UnknownWrongPasswordAndLocked_EachCheckOneHashOfTheSameCost()
    {
        await TestDbSeeder.SeedUserAsync(Factory.Services, KnownEmail, CorrectPassword);
        await SeedLockedUserAsync();
        var hasher = new RecordingPasswordHasher();
        using var host = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPasswordHasher<User>>();
            services.AddSingleton<IPasswordHasher<User>>(hasher);
        }));
        using var client = host.CreateClient();

        async Task<string> CheckedHashAsync(string email, string password)
        {
            hasher.Reset();
            await LoginAsync(client, email, password);
            Assert.Equal(0, hasher.HashCalls);
            return Assert.Single(hasher.VerifiedHashes);
        }

        var known = await CheckedHashAsync(KnownEmail, WrongPassword);
        var unknown = await CheckedHashAsync(UnknownEmail, WrongPassword);
        // Hashes are salted, so a hash made anew for each request would differ
        Assert.Equal(unknown, await CheckedHashAsync("someone.else@nowhere.test", WrongPassword));
        var lockedWrong = await CheckedHashAsync(LockedEmail, WrongPassword);
        var lockedCorrect = await CheckedHashAsync(LockedEmail, CorrectPassword);

        Assert.Equal(CostOf(known), CostOf(unknown));
        Assert.Equal(CostOf(known), CostOf(lockedWrong));
        Assert.Equal(CostOf(known), CostOf(lockedCorrect));
    }

    [Fact]
    public async Task Login_LockedAccount_IsVisibleInTheLogOnly()
    {
        await TestDbSeeder.SeedUserAsync(Factory.Services, LockedEmail, CorrectPassword);
        var log = new RecordingLogger();
        using var host = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddSingleton<ILogger<AuthenticationService>>(log)));
        using var client = host.CreateClient();

        for (var i = 0; i < 4; i++)
            await LoginAsync(client, LockedEmail, WrongPassword);
        Assert.Empty(log.Warnings);

        await LoginAsync(client, LockedEmail, WrongPassword);
        Assert.Contains("locked until", Assert.Single(log.Warnings));

        await LoginAsync(client, LockedEmail, CorrectPassword);
        Assert.Equal(2, log.Warnings.Count);
        Assert.Contains("is locked", log.Warnings[1]);
    }

    [Fact]
    public async Task PasswordReset_UnlocksTheAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedLockedUserAsync();
        await Client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = LockedEmail }, ct);
        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, LockedEmail);
        const string newPassword = "NewPass456!";

        var reset = await Client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new { email = LockedEmail, token, newPassword, confirmPassword = newPassword }, ct);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Client, LockedEmail, newPassword)).StatusCode);
    }

    /// <summary>
    /// The first 13 bytes of an ASP.NET Core Identity hash hold everything that decides
    /// its cost: format, algorithm, iteration count and salt length.
    /// </summary>
    private static (string Header, int Length) CostOf(string passwordHash)
    {
        var bytes = Convert.FromBase64String(passwordHash);
        return (Convert.ToHexString(bytes[..13]), bytes.Length);
    }

    private sealed class RecordingPasswordHasher : IPasswordHasher<User>
    {
        private readonly PasswordHasher<User> _inner = new();
        public List<string> VerifiedHashes { get; } = [];
        public int HashCalls { get; private set; }

        public void Reset()
        {
            VerifiedHashes.Clear();
            HashCalls = 0;
        }

        public string HashPassword(User user, string password)
        {
            HashCalls++;
            return _inner.HashPassword(user, password);
        }

        public PasswordVerificationResult VerifyHashedPassword(
            User user, string hashedPassword, string providedPassword)
        {
            VerifiedHashes.Add(hashedPassword);
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    private sealed class RecordingLogger : ILogger<AuthenticationService>
    {
        public List<string> Warnings { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Warnings.Add(formatter(state, exception));
        }
    }
}
