using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SplitDuo.Core.Domain.Base;
using SplitDuo.Core.Domain.Enums;

namespace SplitDuo.Core.Domain.Entities;

[Table("group_members")]
[Index(nameof(UserId))]
[Index(nameof(GroupId))]
public class GroupMember : AuditableAndSoftDeletableEntity
{
    [Column("id"), Key] public int Id { get; set; }
    [Column("group_id")] public int GroupId { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("role_id")] public int RoleId { get; set; } = (int)GroupRole.Member;
    [Column("alias_id")] public int? AliasId { get; set; }

    /// <summary>
    /// 1-based number that decides the person's color in this group; it never changes while they are a member.
    /// Nullable so that an app version from before this column can still insert members after a rollback.
    /// </summary>
    [Column("person_slot")] public int? PersonSlot { get; set; }

    [ForeignKey(nameof(GroupId))] public virtual Group Group { get; set; } = null!;
    [ForeignKey(nameof(UserId))] public virtual User User { get; set; } = null!;
    [ForeignKey(nameof(AliasId))] public virtual Alias? Alias { get; set; }

    [NotMapped]
    public GroupRole Role
    {
        get => (GroupRole)RoleId;
        set => RoleId = (int)value;
    }
}