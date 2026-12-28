using System.ComponentModel.DataAnnotations;

namespace SplitDuo.Api.Features.Authentication.Dto;

public class ForgotPasswordRequestDto : IAccountRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}