using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Persistence;
using Xunit;

namespace SplitDuo.Tests.Unit;

public class SoftDeleteQueryFilterTests
{
    private static AppDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated();

        return context;
    }

    private static void SeedUser(AppDbContext context)
    {
        context.Users.Add(new User
        {
            Id = 1,
            Guid = Guid.NewGuid(),
            Email = "user@splitduo.local",
            PasswordHash = "hash",
            FirstName = "User",
            LastName = "Test"
        });
    }

    private static Group NewGroup(int id, long? deletedAt) => new()
    {
        Id = id,
        Guid = Guid.NewGuid(),
        Name = $"Group {id}",
        CreatedBy = 1,
        DeletedAt = deletedAt
    };

    [Fact]
    public async Task DeletedEntity_IsHiddenFromQueries_AndVisibleWithIgnoreQueryFilters()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = CreateContext(connection);

        SeedUser(context);
        context.Groups.Add(NewGroup(id: 1, deletedAt: 1));
        await context.SaveChangesAsync();

        Assert.Equal(0, await context.Groups.CountAsync());
        Assert.Equal(1, await context.Groups.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task DeletedPrincipal_HidesRequiredDependents_OnInclude()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = CreateContext(connection);

        SeedUser(context);
        context.Groups.AddRange(
            NewGroup(id: 1, deletedAt: null),
            NewGroup(id: 2, deletedAt: 1));
        context.Expenses.AddRange(
            NewExpense(1, groupId: 1),
            NewExpense(2, groupId: 2));
        await context.SaveChangesAsync();

        // EF elides Include in aggregate queries, so materialize before counting.
        var viaInclude = await context.Expenses.Include(e => e.Group).ToListAsync();

        Assert.Single(viaInclude);
        Assert.Equal(2, await context.Expenses.IgnoreQueryFilters().CountAsync());
    }

    private static Expense NewExpense(int id, int groupId) => new()
    {
        Id = id,
        Guid = Guid.NewGuid(),
        GroupId = groupId,
        Title = $"Expense {id}",
        Amount = 10m,
        PaidBy = 1,
        ExpenseDate = new DateOnly(2026, 1, 1),
        CategoryId = 1,
        PaymentModeId = 1,
        ExpenseTypeId = 1
    };

    [Fact]
    public async Task SoftDeletedAlias_StaysVisible_BecauseHistoricalSplitsReferenceIt()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = CreateContext(connection);

        SeedUser(context);
        context.Groups.Add(NewGroup(id: 1, deletedAt: null));
        context.Aliases.Add(new Alias
        {
            Id = 1,
            Guid = Guid.NewGuid(),
            GroupId = 1,
            Name = "Deleted alias",
            IsSingleton = true,
            DeletedAt = 1
        });
        await context.SaveChangesAsync();

        // Alias is deliberately excluded from the filter set: member removal soft-deletes an
        // empty alias while historical ExpenseAliasSplit rows keep pointing at it (EXT-003).
        Assert.Equal(1, await context.Aliases.CountAsync());
    }
}
