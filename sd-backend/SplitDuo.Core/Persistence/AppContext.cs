using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Interfaces;

namespace SplitDuo.Core.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.ComplexProperty(u => u.Settings, s => s.ToJson("settings"));
            // The case-insensitive unique index (lower(email) WHERE deleted_at IS NULL)
            // is a raw-SQL expression index in the AddVerifiedEmailChange migration.
            // EF Core cannot model an expression index, so it is intentionally absent
            // here; do not "fix" the snapshot by adding a plain index on Email.
        });

        // Partial / mixed-sort-order indexes (not expressible via [Index] attributes).
        // HasFilter uses raw SQL against DB column names (snake_case).
        modelBuilder.Entity<Expense>(e =>
        {
            e.HasIndex(x => new { x.GroupId, x.ExpenseDate, x.CreatedAt }).HasFilter("deleted_at IS NULL");
            e.HasIndex(x => new { x.GroupId, x.CategoryId, x.ExpenseDate }).HasFilter("deleted_at IS NULL");
            e.HasIndex(x => new { x.GroupId, x.ExpenseTypeId, x.ExpenseDate }).HasFilter("deleted_at IS NULL");
        });

        modelBuilder.Entity<GroupMember>(e =>
        {
            e.HasIndex(x => new { x.GroupId, x.UserId }).HasFilter("deleted_at IS NULL");
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasIndex(x => x.RetryCount).HasFilter("sent_at IS NULL");
            e.HasIndex(x => x.SentAt).HasFilter("sent_at IS NOT NULL");
        });

        modelBuilder.Entity<RecurringExpenseInstance>(e =>
        {
            e.HasIndex(x => x.StatusId).HasFilter("expense_id IS NULL AND deleted_at IS NULL");
        });

        modelBuilder.Entity<RecurringExpenseTemplate>(e =>
        {
            e.HasIndex(x => x.AnchorDate).HasFilter("is_active AND deleted_at IS NULL");
        });

        modelBuilder.Entity<AiCallLog>(e =>
        {
            e.HasIndex(x => new { x.Success, x.RequestedAt, x.Id }).IsDescending(false, true, true);
            // Default admin view filters on time only (no success), so it needs its own ordered index.
            e.HasIndex(x => new { x.RequestedAt, x.Id }).IsDescending(true, true);
        });

        ApplySoftDeleteQueryFilters(modelBuilder);
    }

    /// <summary>
    /// Hides soft-deleted rows everywhere instead of relying on ~60 hand-written
    /// <c>&amp;&amp; x.DeletedAt == null</c> predicates. Registered by reflection so a new
    /// soft-deletable entity inherits the filter without anyone remembering to add it.
    /// </summary>
    private static void ApplySoftDeleteQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType)) continue;

            // Two entities are deliberately excluded, both because their history outlives their
            // soft delete and every read path already filters them explicitly:
            //  - User: deleting a user does not cascade to their groups or expenses, so a filter
            //    would inner-join away the history of still-active groups.
            //  - Alias: member removal soft-deletes an empty alias while ExpenseAliasSplit rows
            //    keep pointing at it (EXT-003). A filter would drop those historical splits from
            //    expense detail, recurring DTOs and CSV export, contradicting the balance summary.
            if (entityType.ClrType == typeof(User) || entityType.ClrType == typeof(Alias)) continue;

            typeof(AppDbContext)
                .GetMethod(nameof(SetSoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(null, [modelBuilder]);
        }
    }

    private static void SetSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ISoftDeletableEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => e.DeletedAt == null);
    }

    public DbSet<Expense> Expenses { get; set; }
    public DbSet<ExpenseSplit> ExpenseSplits { get; set; }
    public DbSet<ExpenseAttachment> ExpenseAttachments { get; set; }
    public DbSet<UserAvatar> UserAvatars { get; set; }
    public DbSet<Group> Groups { get; set; }
    public DbSet<GroupMember> GroupMembers { get; set; }
    public DbSet<Import> Imports { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<TwoFactorToken> TwoFactorTokens { get; set; }
    public DbSet<InvitationToken> InvitationTokens { get; set; }
    public DbSet<AiCallLog> AiCallLogs { get; set; }
    public DbSet<Alias> Aliases { get; set; }
    public DbSet<ExpenseAliasSplit> ExpenseAliasSplits { get; set; }
    public DbSet<RecurringExpenseTemplate> RecurringExpenseTemplates { get; set; }
    public DbSet<RecurringExpenseTemplateSplit> RecurringExpenseTemplateSplits { get; set; }
    public DbSet<RecurringExpenseTemplateAliasSplit> RecurringExpenseTemplateAliasSplits { get; set; }
    public DbSet<RecurringExpenseInstance> RecurringExpenseInstances { get; set; }
    public DbSet<RecurringExpenseInstanceSplit> RecurringExpenseInstanceSplits { get; set; }
    public DbSet<RecurringExpenseInstanceAliasSplit> RecurringExpenseInstanceAliasSplits { get; set; }
    public DbSet<PushSubscription> PushSubscriptions { get; set; }
}