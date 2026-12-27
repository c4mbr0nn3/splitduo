using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SplitDuo.Core.Domain.Entities;

namespace SplitDuo.Api.Features.Authentication.Services;

/// <summary>
/// The hash that login checks when the email has no account. Without it an unknown
/// email answers about 40 ms faster than a known one, and one request tells them apart.
/// It uses the configured hasher options, so checking it costs the same as a real hash.
/// Register it as a singleton: creating it per request would double the work and bring
/// the difference back.
/// </summary>
public class UnknownUserPasswordHash(IOptions<PasswordHasherOptions> options)
{
    public string Value { get; } = new PasswordHasher<User>(options)
        .HashPassword(null!, Guid.NewGuid().ToString());
}
