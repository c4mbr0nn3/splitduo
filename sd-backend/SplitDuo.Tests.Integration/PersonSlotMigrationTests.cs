using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Persistence;

namespace SplitDuo.Tests.Integration;

/// <summary>
/// Runs the real <c>AddGroupMemberPersonSlot</c> migration on existing memberships. Until then the
/// frontend numbered people by sorting their public GUIDs, so that order must decide the slots.
/// </summary>
public class PersonSlotMigrationTests : IntegrationTest
{
    private const string PreviousMigrationId = "20261122094801_AddGroupArchivedAt";

    public PersonSlotMigrationTests(SplitDuoApiFactory factory) : base(factory) { }

    [Fact]
    public async Task Migration_NumbersCurrentMembersOfEachGroupByGuid()
    {
        var ct = TestContext.Current.CancellationToken;
        // The migrator keeps using this scope's DbContext, so the scope stays open for the whole test.
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.Database.GetService<IMigrator>();

        // GUID order is the reverse of the insertion order, so numbering by the integer id would fail.
        var people = Enumerable.Range(1, 10)
            .Select(number => CreateUser(guidOrder: 11 - number))
            .ToDictionary(user => user.FirstName);
        db.Users.AddRange(people.Values);
        await db.SaveChangesAsync(ct);

        var creatorId = people["P01"].Id;
        var bigGroup = new Group { Name = "Ten people", CreatedBy = creatorId };
        var smallGroup = new Group { Name = "With a former member", CreatedBy = creatorId };
        var duplicateGroup = new Group { Name = "With a duplicate membership", CreatedBy = creatorId };
        db.Groups.AddRange(bigGroup, smallGroup, duplicateGroup);
        await db.SaveChangesAsync(ct);

        people["P05"].DeletedAt = 1;
        db.GroupMembers.AddRange(people.Values.Select(user => Membership(bigGroup, user)));
        var formerMembership = Membership(smallGroup, people["P02"], leftAt: 1);
        db.GroupMembers.AddRange(
            Membership(smallGroup, people["P01"]),
            formerMembership,
            Membership(smallGroup, people["P05"]),
            Membership(smallGroup, people["P09"]),
            Membership(duplicateGroup, people["P01"]),
            Membership(duplicateGroup, people["P01"]),
            Membership(duplicateGroup, people["P02"]));
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        try
        {
            await migrator.MigrateAsync(PreviousMigrationId, ct);
        }
        finally
        {
            // The database is shared by all tests, so never leave it on the old schema.
            await migrator.MigrateAsync(cancellationToken: CancellationToken.None);
        }

        Assert.Equal(
            new Dictionary<string, int?>
            {
                ["P01"] = 1, ["P02"] = 2, ["P03"] = 3, ["P04"] = 4, ["P05"] = 5,
                ["P06"] = 6, ["P07"] = 7, ["P08"] = 8, ["P09"] = 9, ["P10"] = 10,
            },
            await GetSlotsAsync(db, bigGroup.Id));
        // P02 has left and takes no number; P05 has a deleted account but is still a member.
        Assert.Equal(
            new Dictionary<string, int?> { ["P01"] = 1, ["P05"] = 2, ["P09"] = 3 },
            await GetSlotsAsync(db, smallGroup.Id));
        // Both memberships of P01 are the same person, so they share a number and P02 is still second.
        var duplicateGroupSlots = await db.GroupMembers
            .Where(member => member.GroupId == duplicateGroup.Id)
            .OrderBy(member => member.User.Guid)
            .Select(member => member.PersonSlot)
            .ToListAsync(ct);
        Assert.Equal([1, 1, 2], duplicateGroupSlots);

        var formerSlot = await db.GroupMembers.IgnoreQueryFilters()
            .Where(member => member.Id == formerMembership.Id)
            .Select(member => member.PersonSlot)
            .SingleAsync(ct);
        Assert.Null(formerSlot);
    }

    private static User CreateUser(int guidOrder) => new()
    {
        Guid = Guid.Parse($"01900000-0000-7000-8000-0000000000{guidOrder:x2}"),
        Email = $"p{guidOrder:00}@localhost",
        FirstName = $"P{guidOrder:00}",
        PasswordHash = "unused",
        SecurityStamp = "unused",
        Settings = new UserSettings(),
    };

    // No slot, like every membership from before the migration.
    private static GroupMember Membership(Group group, User user, long? leftAt = null) =>
        new() { GroupId = group.Id, UserId = user.Id, DeletedAt = leftAt };

    private static Task<Dictionary<string, int?>> GetSlotsAsync(AppDbContext db, int groupId) =>
        db.GroupMembers
            .Where(member => member.GroupId == groupId)
            .Select(member => new { member.User.FirstName, member.PersonSlot })
            .ToDictionaryAsync(member => member.FirstName, member => member.PersonSlot,
                TestContext.Current.CancellationToken);
}
