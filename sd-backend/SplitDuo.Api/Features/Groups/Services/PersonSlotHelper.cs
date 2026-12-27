using Microsoft.EntityFrameworkCore;
using SplitDuo.Core.Persistence;

namespace SplitDuo.Api.Features.Groups.Services;

/// <summary>
/// Picks the slot number of a new group member, which decides their color in that group.
/// </summary>
public static class PersonSlotHelper
{
    public const int FirstSlot = 1;

    /// <summary>
    /// The lowest slot no current member holds, so a slot freed by someone who left is used again.
    /// Two people joining at the same instant can get the same slot. That only repeats a color,
    /// which is not worth a lock.
    /// </summary>
    public static async Task<int> GetLowestFreeSlotAsync(IUnitOfWork unitOfWork, int groupId)
    {
        var takenSlots = await unitOfWork.GroupMembers
            .Where(gm => gm.GroupId == groupId && gm.DeletedAt == null && gm.PersonSlot != null)
            .Select(gm => gm.PersonSlot!.Value)
            .ToHashSetAsync();

        var slot = FirstSlot;
        while (takenSlots.Contains(slot)) slot++;
        return slot;
    }
}
