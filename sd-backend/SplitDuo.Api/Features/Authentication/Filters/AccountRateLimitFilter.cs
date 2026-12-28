using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SplitDuo.Api.Extensions;
using SplitDuo.Api.Features.Authentication.Dto;

namespace SplitDuo.Api.Features.Authentication.Filters;

/// <summary>Counts requests per account email. One instance for the whole app, because it holds the counters.</summary>
public sealed class AccountRateLimiter(PartitionedRateLimiter<string> limiter) : IDisposable
{
    public static AccountRateLimiter Create() => new(PartitionedRateLimiter.Create<string, string>(
        accountKey => RateLimitPartition.GetSlidingWindowLimiter(
            accountKey,
            // 15 per 15 minutes = 60/hour (NIST SP 800-63B §5.2.2 allows ≤ 100)
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(15),
                SegmentsPerWindow = 3,
                QueueLimit = 0,
            })));

    public bool TryCount(string accountKey)
    {
        using var lease = limiter.AttemptAcquire(accountKey);
        return lease.IsAcquired;
    }

    public void Dispose() => limiter.Dispose();
}

/// <summary>
/// Limits an action per account email. It runs after model binding, so it counts the same
/// address the action uses. Reading the body separately would let a request that the two
/// readers understand differently skip the limit. The limit per IP has already run by then,
/// which also bounds how many addresses one client can make the limiter remember.
/// </summary>
public sealed class AccountRateLimitFilter(AccountRateLimiter limiter) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var accountKey = AuthRateLimiting.NormalizeAccountKey(FindEmail(context.ActionArguments));
        if (accountKey is null || limiter.TryCount(accountKey))
            return;

        // A status code result would get a problem details body, and a 429 must stay empty
        AuthRateLimiting.WriteTooManyRequests(context.HttpContext.Response);
        context.Result = new EmptyResult();
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }

    private static string? FindEmail(IDictionary<string, object?> arguments)
    {
        var body = arguments.Values.OfType<IAccountRequest>().FirstOrDefault();
        return body is not null ? body.Email : arguments.TryGetValue("email", out var email) ? email as string : null;
    }
}
