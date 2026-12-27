namespace SplitDuo.Api.Features.Common.Dto;

public class UserInfoDto
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? LastName { get; set; }
    public bool HasAvatar { get; set; }
}

public class UserBasicInfoDto
{
    public string Id { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? LastName { get; set; }
    public bool HasAvatar { get; set; }
    /// <summary>
    /// Decides the person's color in the group. Only set where the response lists a group's members;
    /// null on expenses and settlements, which know the user but not their membership.
    /// </summary>
    public int? PersonSlot { get; set; }
}