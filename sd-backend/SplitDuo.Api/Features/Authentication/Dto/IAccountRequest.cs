namespace SplitDuo.Api.Features.Authentication.Dto;

/// <summary>A request body that names an account by email, so it counts for that account's rate limit.</summary>
public interface IAccountRequest
{
    string Email { get; }
}
