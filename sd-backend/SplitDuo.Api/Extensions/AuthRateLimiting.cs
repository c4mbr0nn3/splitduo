using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace SplitDuo.Api.Extensions;

// SEC-02: two-dimensional rate limiting for auth endpoints. The policies here key on
// the client IP; AccountRateLimitFilter keys on the account email, after model binding.
// /health and /health/details carry the named "health" policy; /health/live is unlimited.
public static class AuthRateLimiting
{
    public const string AuthPolicyName = "auth";
    public const string AuthRefreshPolicyName = "auth-refresh";
    public const string HealthPolicyName = "health";

    public static RateLimiterOptions AddRateLimitingPolicies(this RateLimiterOptions options)
    {
        options.AddPolicy(AuthPolicyName, httpContext =>
            RateLimitPartition.GetSlidingWindowLimiter(
                "ip:" + NormalizeIpKey(httpContext.Connection.RemoteIpAddress),
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 3,
                    QueueLimit = 0,
                }));

        options.AddPolicy(AuthRefreshPolicyName, httpContext =>
            RateLimitPartition.GetSlidingWindowLimiter(
                "ip:" + NormalizeIpKey(httpContext.Connection.RemoteIpAddress),
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 3,
                    QueueLimit = 0,
                }));

        options.AddPolicy("receipt-scan", httpContext =>
        {
            var partitionKey = httpContext.User.FindFirst("userId")?.Value
                               ?? httpContext.Connection.RemoteIpAddress?.ToString()
                               ?? "anon";
            return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
        });

        // Deliberately fixed-window: this is an abuse brake, not an account guard,
        // and 60/min is far above any legitimate probe cadence (container: 2/min,
        // uptime monitor: 1/min). A boundary burst of 120/min still cannot reach
        // the database because CachedHealthCheck serves the cached result.
        options.AddPolicy(HealthPolicyName, httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                "ip:" + NormalizeIpKey(httpContext.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // RFC 6585 §4: Retry-After hints when to retry; RFC 9110 §10.2.3 for field semantics.
        // Status code is set explicitly here (OnRejected bypasses RejectionStatusCode).
        options.OnRejected = (ctx, _) =>
        {
            WriteTooManyRequests(ctx.HttpContext.Response);
            return ValueTask.CompletedTask;
        };

        return options;
    }

    public static void WriteTooManyRequests(HttpResponse response)
    {
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.Headers.RetryAfter = "60";
    }

    /// <summary>
    /// Builds a stable per-IP partition key: IPv4 is used as-is; IPv4-mapped
    /// IPv6 is mapped back to IPv4; plain IPv6 is normalized to its /64 network
    /// prefix (individual addresses within one /64 share a bucket).
    /// </summary>
    public static string NormalizeIpKey(IPAddress? remoteIp)
    {
        if (remoteIp is null)
            return "unknown";

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (remoteIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            return remoteIp.ToString();

        // IPv6: key on the /64 network prefix, not the full address.
        var bytes = remoteIp.GetAddressBytes();
        if (bytes.Length == 16)
            Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString();
    }

    /// <summary>
    /// Builds a bounded, deterministic per-account partition key: lowercase,
    /// trimmed; inputs longer than 256 chars are hashed (same input → same key).
    /// </summary>
    public static string? NormalizeAccountKey(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
            return null;

        var normalized = rawEmail.Trim().ToLowerInvariant();
        if (normalized.Length > 256)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            return "long:" + Convert.ToHexString(hash).ToLowerInvariant();
        }

        return normalized;
    }
}
