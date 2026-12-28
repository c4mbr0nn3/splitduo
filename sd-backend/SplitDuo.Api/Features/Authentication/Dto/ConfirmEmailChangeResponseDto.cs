namespace SplitDuo.Api.Features.Authentication.Dto;

public class ConfirmEmailChangeResponseDto
{
    /// <summary>The account that changed, so that a browser signed in to another one keeps its session.</summary>
    public string UserId { get; set; } = "";
}
