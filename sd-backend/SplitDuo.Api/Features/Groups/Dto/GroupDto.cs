using System.Text.Json.Serialization;

namespace SplitDuo.Api.Features.Groups.Dto;

public class GroupDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string CreatedByUserId { get; set; } = "";
    public int MemberCount { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }

    public decimal NetBalance { get; set; }
    public bool UseAliases { get; set; }
    public bool AliasSetupFinalized { get; set; }

    /// <summary>"active" or "archived". Deleted groups never reach a DTO.</summary>
    public string Status { get; set; } = "active";

    /// <summary>Unix seconds when the group was archived; null while active.</summary>
    public long? ArchivedAt { get; set; }

    [JsonIgnore] public int OriginalId { get; set; }
}