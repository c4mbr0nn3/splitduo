using System.Net.Http.Json;
using SplitDuo.Api.Features.Aliases.Dto;
using SplitDuo.Api.Features.Common.Dto;
using SplitDuo.Api.Features.Expenses.Dto;
using SplitDuo.Api.Features.Groups.Dto;
using SplitDuo.Api.Features.Invitations.Dto;
using SplitDuo.Tests.Integration.Support;

namespace SplitDuo.Tests.Integration;

/// <summary>
/// Each member of a group holds a slot number, which the frontend turns into their colour.
/// It must not move when somebody else joins or leaves.
/// </summary>
public class PersonSlotTests : IntegrationTest
{
    public PersonSlotTests(SplitDuoApiFactory factory) : base(factory) { }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddMember_TakesLowestFreeSlot_AndMovesNobodyElse(bool useAliases)
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: useAliases);
        await AddMemberAsync(client, group.Id, "b@localhost");
        await AddMemberAsync(client, group.Id, "c@localhost");

        Assert.Equal(
            new Dictionary<string, int?> { ["admin@splitduo.local"] = 1, ["b@localhost"] = 2, ["c@localhost"] = 3 },
            await GetSlotsAsync(client, group.Id));

        await RemoveMemberAsync(client, group.Id, "b@localhost");
        var added = await AddMemberAsync(client, group.Id, "d@localhost");
        Assert.Equal(2, added.PersonSlot);
        await AddMemberAsync(client, group.Id, "b@localhost", isNewUser: false);

        Assert.Equal(
            new Dictionary<string, int?>
            {
                ["admin@splitduo.local"] = 1, ["d@localhost"] = 2, ["c@localhost"] = 3, ["b@localhost"] = 4,
            },
            await GetSlotsAsync(client, group.Id));
    }

    [Fact]
    public async Task InvitedExistingUser_TakesSlotFreedByFormerMember()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await CreateGroupWithFreeSlotTwoAsync(client);
        await TestDbSeeder.SeedUserAsync(Factory.Services, "invited@localhost");

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/invitations",
            new { email = "invited@localhost" }, TestContext.Current.CancellationToken);

        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<SendInvitationResponseDto>>(
            TestContext.Current.CancellationToken);
        Assert.Equal(2, body!.Data!.Member!.PersonSlot);
        Assert.Equal(2, (await GetSlotsAsync(client, group.Id))["invited@localhost"]);
    }

    [Fact]
    public async Task NewUserAcceptingInvitations_TakesLowestFreeSlotOfEachGroup()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var groupWithFreeSlot = await CreateGroupWithFreeSlotTwoAsync(client);
        var fullGroup = await client.CreateGroupAsync(name: "No free slot");
        await AddMemberAsync(client, fullGroup.Id, "b@localhost", isNewUser: false);

        foreach (var groupId in new[] { groupWithFreeSlot.Id, fullGroup.Id })
        {
            await client.PostAsJsonAsync($"/api/v1/groups/{groupId}/invitations", new { email = "new@localhost" }, ct);
        }

        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, "new@localhost");
        var response = await Client.PostAsJsonAsync("/api/v1/invitations/accept", new
        {
            token, firstName = "New", lastName = "User",
            password = "StrongPass1!", confirmPassword = "StrongPass1!",
        }, ct);
        response.EnsureSuccessStatusCode();

        Assert.Equal(2, (await GetSlotsAsync(client, groupWithFreeSlot.Id))["new@localhost"]);
        Assert.Equal(3, (await GetSlotsAsync(client, fullGroup.Id))["new@localhost"]);
    }

    [Fact]
    public async Task ChangingRole_ReturnsUnchangedSlot()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await AddMemberAsync(client, group.Id, "b@localhost");
        var userId = await TestDbSeeder.GetUserGuidAsync(Factory.Services, "b@localhost");

        var response = await client.PutAsJsonAsync(
            $"/api/v1/groups/{group.Id}/members/{userId}/role", new { role = "admin" }, ct);

        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<GroupMemberDto>>(ct);
        Assert.Equal(2, body!.Data!.PersonSlot);
    }

    [Fact]
    public async Task NormalGroup_BalancesSummaryAndStats_CarrySlots()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await CreateGroupWithFreeSlotTwoAsync(client);

        var balances = await GetDataAsync<List<BalanceDto>>(client, $"groups/{group.Id}/balances");
        var summary = await GetDataAsync<BalanceSummaryDto>(client, $"groups/{group.Id}/balances/summary");
        var stats = await GetDataAsync<GroupStatsDto>(client, $"groups/{group.Id}/stats");

        var expected = await GetSlotsByUserIdAsync(client, group.Id);
        Assert.Equal([1, 3], expected.Values.Order());
        Assert.Equal(expected, SlotsOf(balances.Select(balance => balance.User)));
        Assert.Equal(expected, SlotsOf(summary.Balances.Select(balance => balance.User)));
        Assert.Equal(expected, SlotsOf(stats.Balances.Select(balance => balance.User)));
    }

    [Fact]
    public async Task SubgroupGroup_AliasesBalancesAndSummary_CarrySlots()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await CreateGroupWithFreeSlotTwoAsync(client, useAliases: true);

        var aliases = await GetDataAsync<List<AliasDto>>(client, $"groups/{group.Id}/aliases");
        var balances = await GetDataAsync<List<AliasBalanceDto>>(client, $"groups/{group.Id}/balances");
        var summary = await GetDataAsync<AliasBalanceSummaryDto>(client, $"groups/{group.Id}/balances/summary");

        var expected = await GetSlotsByUserIdAsync(client, group.Id);
        Assert.Equal([1, 3], expected.Values.Order());
        Assert.Equal(expected, SlotsOf(aliases.SelectMany(alias => alias.Members)));
        Assert.Equal(expected, SlotsOf(balances.SelectMany(balance => balance.Members)));
        Assert.Equal(expected, SlotsOf(summary.Balances.SelectMany(balance => balance.Members)));
    }

    private static Dictionary<string, int?> SlotsOf(IEnumerable<UserBasicInfoDto> people) =>
        people.ToDictionary(person => person.Id, person => person.PersonSlot);

    private static async Task<Dictionary<string, int?>> GetSlotsByUserIdAsync(HttpClient client, string groupId) =>
        (await GetDataAsync<List<GroupMemberDto>>(client, $"groups/{groupId}/members"))
        .ToDictionary(member => member.UserId, member => member.PersonSlot);

    private static async Task<T> GetDataAsync<T>(HttpClient client, string path)
    {
        var body = await client.GetFromJsonAsync<ApiResponseDto<T>>(
            $"/api/v1/{path}", TestContext.Current.CancellationToken);
        return body!.Data!;
    }

    /// <summary>Slot 1 is the admin and slot 3 is c@localhost; b@localhost had slot 2 and has left.</summary>
    private async Task<GroupDto> CreateGroupWithFreeSlotTwoAsync(HttpClient client, bool useAliases = false)
    {
        var group = await client.CreateGroupAsync(useAliases: useAliases);
        await AddMemberAsync(client, group.Id, "b@localhost");
        await AddMemberAsync(client, group.Id, "c@localhost");
        await RemoveMemberAsync(client, group.Id, "b@localhost");
        return group;
    }

    private async Task<GroupMemberDto> AddMemberAsync(HttpClient client, string groupId, string email, bool isNewUser = true)
    {
        if (isNewUser)
            await TestDbSeeder.SeedUserAsync(Factory.Services, email);

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{groupId}/members",
            new { userEmail = email, role = "member" }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<GroupMemberDto>>(
            TestContext.Current.CancellationToken);
        return body!.Data!;
    }

    private async Task RemoveMemberAsync(HttpClient client, string groupId, string email)
    {
        var userId = await TestDbSeeder.GetUserGuidAsync(Factory.Services, email);
        var response = await client.DeleteAsync($"/api/v1/groups/{groupId}/members/{userId}",
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<Dictionary<string, int?>> GetSlotsAsync(HttpClient client, string groupId) =>
        (await GetDataAsync<List<GroupMemberDto>>(client, $"groups/{groupId}/members"))
        .ToDictionary(member => member.User.Email, member => member.PersonSlot);
}
