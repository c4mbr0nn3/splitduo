using SplitDuo.Api.Features.Common.Dto;

namespace SplitDuo.Api.Features.Groups.Dto;

public class GroupMemberDto
{
    public string GroupId { get; set; } = "";
    public string UserId { get; set; } = "";
    public UserInfoDto User { get; set; } = new();
    public string Role { get; set; } = "";
    public long JoinedAt { get; set; }
    /// <summary>
    /// Decides the person's color in this group. Null for a membership added by an app version without slots.
    /// </summary>
    public int? PersonSlot { get; set; }
}