using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SplitDuo.Core.Domain.Base;
using SplitDuo.Core.Domain.Enums;

namespace SplitDuo.Core.Domain.Entities;

[Table("groups")]
[Index(nameof(Guid), IsUnique = true)]
public class Group : AuditableAndSoftDeletableEntity
{
    [Column("id"), Key] public int Id { get; set; }
    [Column("guid")] public Guid Guid { get; set; } = Guid.CreateVersion7();
    [Column("name"), MaxLength(200)] public string Name { get; set; } = "";

    [Column("description"), MaxLength(255)]
    public string? Description { get; set; }

    [Column("created_by")] public int CreatedBy { get; set; }
    [Column("use_aliases")] public bool UseAliases { get; set; }
    [Column("alias_setup_finalized")] public bool AliasSetupFinalized { get; set; }

    // Archive is a reversible lifecycle state, not a delete: an archived group stays readable
    // and can be unarchived or (later) deleted. DeletedAt always wins over ArchivedAt.
    [Column("archived_at")] public long? ArchivedAt { get; set; }

    [NotMapped]
    public GroupStatus Status => DeletedAt != null
        ? GroupStatus.Deleted
        : ArchivedAt != null
            ? GroupStatus.Archived
            : GroupStatus.Active;

    [ForeignKey(nameof(CreatedBy))] public virtual User? CreatedByUser { get; set; }
    public virtual ICollection<GroupMember> GroupMembers { get; set; } = new List<GroupMember>();
    public virtual ICollection<Alias> Aliases { get; set; } = new List<Alias>();
}