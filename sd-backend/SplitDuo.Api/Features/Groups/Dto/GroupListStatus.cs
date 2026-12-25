namespace SplitDuo.Api.Features.Groups.Dto;

/// <summary>
/// Which slice of the group list to return. Active is the default; there is deliberately
/// no "all" value so an archived group is only ever listed where the UI asks for it.
/// </summary>
public enum GroupListStatus
{
    Active = 1,
    Archived = 2
}
