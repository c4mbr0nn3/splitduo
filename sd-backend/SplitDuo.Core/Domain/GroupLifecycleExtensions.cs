using SplitDuo.Core.Domain.Entities;

namespace SplitDuo.Core.Domain;

public static class GroupLifecycleExtensions
{
    /// <summary>
    /// An archived group is read-only: every read works, every write is rejected until the
    /// group is unarchived. A deleted group is never writable (it is also hidden by the query filter).
    /// </summary>
    public static bool IsWritable(this Group group) => group.ArchivedAt is null && group.DeletedAt is null;
}
