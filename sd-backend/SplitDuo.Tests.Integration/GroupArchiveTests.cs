using System.Net;
using System.Net.Http.Json;
using SplitDuo.Api.Features.Common.Dto;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SplitDuo.Api.Features.Aliases.Dto;
using SplitDuo.Api.Features.ExpenseAttachments.Dto;
using SplitDuo.Api.Features.Expenses.Dto;
using SplitDuo.Api.Features.Groups.Dto;
using SplitDuo.Api.Features.Invitations.Dto;
using SplitDuo.Api.Features.Users.Dto;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Enums;
using SplitDuo.Core.Persistence;
using SplitDuo.Tests.Integration.Support;

namespace SplitDuo.Tests.Integration;

public class GroupArchiveTests : IntegrationTest
{
    public GroupArchiveTests(SplitDuoApiFactory factory) : base(factory) { }

    private static async Task<HttpResponseMessage> ArchiveAsync(HttpClient client, string groupId) =>
        await client.PostAsync($"/api/v1/groups/{groupId}/archive", null,
            TestContext.Current.CancellationToken);

    private static async Task<HttpResponseMessage> UnarchiveAsync(HttpClient client, string groupId) =>
        await client.PostAsync($"/api/v1/groups/{groupId}/unarchive", null,
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task Archive_AsAdmin_Returns200_WithArchivedStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();

        var response = await ArchiveAsync(client, group.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<GroupDto>>(ct);
        Assert.Equal("archived", body!.Data!.Status);
        Assert.NotNull(body.Data.ArchivedAt);
        Assert.True(body.Data.ArchivedAt > 0);
    }

    [Fact]
    public async Task Archive_Twice_IsIdempotent_AndKeepsTimestamp()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();

        var first = await ArchiveAsync(client, group.Id);
        var firstBody = await first.Content.ReadFromJsonAsync<ApiResponseDto<GroupDto>>(ct);

        AdvanceTime(TimeSpan.FromMinutes(5));
        var second = await ArchiveAsync(client, group.Id);
        var secondBody = await second.Content.ReadFromJsonAsync<ApiResponseDto<GroupDto>>(ct);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(firstBody!.Data!.ArchivedAt, secondBody!.Data!.ArchivedAt);
    }

    [Fact]
    public async Task Unarchive_Returns200_WithActiveStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);

        var response = await UnarchiveAsync(client, group.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<GroupDto>>(ct);
        Assert.Equal("active", body!.Data!.Status);
        Assert.Null(body.Data.ArchivedAt);
    }

    [Fact]
    public async Task Archive_AsNonAdminMember_Returns403()
    {
        var (adminClient, groupId, _, _) = await SetupGroupWithTwoMembersAsync();
        var memberEmail = "u2@localhost";
        var memberClient = await CreateAuthenticatedClientAsync(memberEmail, "changeme123");

        var response = await ArchiveAsync(memberClient, groupId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var stillActive = await adminClient.GetFromJsonAsync<ApiResponseDto<GroupDto>>(
            $"/api/v1/groups/{groupId}", TestContext.Current.CancellationToken);
        Assert.Equal("active", stillActive!.Data!.Status);
    }

    [Fact]
    public async Task Archive_GroupOfAnotherUser_Returns403()
    {
        var client = await CreateAuthenticatedClientAsync();
        var foreignGroup = await client.CreateGroupAsync();
        var outsider = await CreateAuthenticatedClientAsync(
            await TestDbSeeder.SeedUserAsync(Factory.Services, "outsider@localhost",
                "changeme123", "Out", "Sider"), "changeme123");

        var response = await ArchiveAsync(outsider, foreignGroup.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateExpense_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/expenses", new
        {
            title = "Blocked",
            amount = 10m,
            paidByUserId = admin.Id,
            expenseDate = "2026-01-15",
            categoryId = 1,
            paymentModeId = 1,
            splits = new[] { new { userId = admin.Id, splitAmount = 10m } },
        }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateExpense_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var expense = await client.CreateExpenseAsync(group.Id, admin.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.PutAsJsonAsync(
            $"/api/v1/groups/{group.Id}/expenses/{expense.Id}",
            new { title = "Renamed", categoryId = 1, paymentModeId = 1 }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteExpense_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var expense = await client.CreateExpenseAsync(group.Id, admin.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.DeleteAsync(
            $"/api/v1/groups/{group.Id}/expenses/{expense.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateSettlement_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var (adminClient, groupId, adminId, user2Id) = await SetupGroupWithTwoMembersAsync();
        await ArchiveAsync(adminClient, groupId);

        var response = await adminClient.PostAsJsonAsync($"/api/v1/groups/{groupId}/settlements", new
        {
            fromUserId = adminId,
            toUserId = user2Id,
            amount = 5m,
            date = "2026-01-20",
            description = (string?)null,
            paymentModeId = (int?)null,
        }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteSettlement_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var (adminClient, groupId, adminId, user2Id) = await SetupGroupWithTwoMembersAsync();
        var settlement = await adminClient.CreateSettlementAsync(groupId, new
        {
            fromUserId = adminId,
            toUserId = user2Id,
            amount = 5m,
            date = "2026-01-20",
            description = (string?)null,
            paymentModeId = (int?)null,
        });
        await ArchiveAsync(adminClient, groupId);

        var response = await adminClient.DeleteAsync(
            $"/api/v1/groups/{groupId}/settlements/{settlement.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UploadAttachment_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var expense = await client.CreateExpenseAsync(group.Id, admin.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.UploadAttachmentAsync(
            group.Id, expense.Id, AttachmentTestExtensions.JpegBytes, "test.jpg");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAttachment_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var expense = await client.CreateExpenseAsync(group.Id, admin.Id);
        var upload = await client.UploadAttachmentAsync(
            group.Id, expense.Id, AttachmentTestExtensions.JpegBytes, "test.jpg");
        var uploaded = await upload.Content.ReadFromJsonAsync<ApiResponseDto<ExpenseAttachmentDto>>(ct);
        await ArchiveAsync(client, group.Id);

        var response = await client.DeleteAsync(
            $"/api/v1/groups/{group.Id}/expenses/{expense.Id}/attachments/{uploaded!.Data!.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetExpenses_OnArchivedGroup_Returns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        await client.CreateExpenseAsync(group.Id, admin.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.GetAsync($"/api/v1/groups/{group.Id}/expenses", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetSettlements_OnArchivedGroup_Returns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var (adminClient, groupId, _, _) = await SetupGroupWithTwoMembersAsync();
        await ArchiveAsync(adminClient, groupId);

        var response = await adminClient.GetAsync($"/api/v1/groups/{groupId}/settlements", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateAlias_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/aliases",
            new { name = "Blocked alias" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAlias_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        var aliasId = (await GetAliasesAsync(client, group.Id))[0].Id;
        await ArchiveAsync(client, group.Id);

        var response = await client.PutAsJsonAsync($"/api/v1/aliases/{aliasId}",
            new { name = "Renamed" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAlias_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        var aliasId = (await GetAliasesAsync(client, group.Id))[0].Id;
        await ArchiveAsync(client, group.Id);

        var response = await client.DeleteAsync($"/api/v1/aliases/{aliasId}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task FinalizeAliasSetup_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsync($"/api/v1/groups/{group.Id}/aliases/finalize",
            null, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AssignMemberToAlias_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        var admin = await client.GetCurrentUserAsync();
        var aliasId = (await GetAliasesAsync(client, group.Id))[0].Id;
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/aliases/{aliasId}/members",
            new { userId = admin.Id }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RemoveMemberFromAlias_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        var admin = await client.GetCurrentUserAsync();
        var aliasId = (await GetAliasesAsync(client, group.Id))[0].Id;
        await ArchiveAsync(client, group.Id);

        var response = await client.DeleteAsync(
            $"/api/v1/aliases/{aliasId}/members/{admin.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAliases_OnArchivedGroup_Returns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync(useAliases: true);
        await ArchiveAsync(client, group.Id);

        var response = await client.GetAsync($"/api/v1/groups/{group.Id}/aliases", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateRecurringExpense_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses",
            RecurringTestHelpers.TemplatePayload(admin.Id,
                new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday), ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateDeleteToggleResumeRecurring_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var template = await client.CreateTemplateAsync(group.Id, admin.Id,
            new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday);
        await ArchiveAsync(client, group.Id);

        var update = await client.PutAsJsonAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/{template.Id}",
            RecurringTestHelpers.TemplatePayload(admin.Id,
                new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday), ct);
        var toggle = await client.PostAsJsonAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/{template.Id}/toggle-active",
            new { isActive = false }, ct);
        var resume = await client.PostAsJsonAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/{template.Id}/resume",
            new { strategy = "skip" }, ct);
        var delete = await client.DeleteAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/{template.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, toggle.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, resume.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task RejectRecurringInstance_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var template = await client.CreateTemplateAsync(group.Id, admin.Id,
            new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday);
        var instanceId = await SeedPendingInstanceAsync(template.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/instances/{instanceId}/reject", null, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ApproveRecurringInstance_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var template = await client.CreateTemplateAsync(group.Id, admin.Id,
            new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday);
        var instanceId = await SeedPendingInstanceAsync(template.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsync(
            $"/api/v1/groups/{group.Id}/recurring-expenses/instances/{instanceId}/approve", null, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<List<AliasDto>> GetAliasesAsync(HttpClient client, string groupId)
    {
        var body = await client.GetFromJsonAsync<ApiResponseDto<List<AliasDto>>>(
            $"/api/v1/groups/{groupId}/aliases", TestContext.Current.CancellationToken);
        return body!.Data!;
    }

    /// <summary>Seeds a PendingApproval instance for the template and returns its API Guid.</summary>
    private async Task<string> SeedPendingInstanceAsync(string templateGuid,
        RecurringExpenseInstanceStatus status = RecurringExpenseInstanceStatus.PendingApproval)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.RecurringExpenseTemplates
            .Include(t => t.Splits)
            .FirstAsync(t => t.Guid.ToString() == templateGuid, ct);

        var instance = new RecurringExpenseInstance
        {
            TemplateId = template.Id,
            PeriodDate = JobToday,
            Amount = template.Amount,
            Status = status,
            ExpenseId = null,
        };
        db.RecurringExpenseInstances.Add(instance);
        await db.SaveChangesAsync(ct);

        foreach (var split in template.Splits)
        {
            db.RecurringExpenseInstanceSplits.Add(new RecurringExpenseInstanceSplit
            {
                InstanceId = instance.Id,
                UserId = split.UserId,
                SplitAmount = split.SplitAmount,
            });
        }

        await db.SaveChangesAsync(ct);
        return instance.Guid.ToString();
    }

    [Fact]
    public async Task InviteToArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/invitations",
            new { email = "invitee@localhost" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ResendInvitation_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var invitation = await CreateInvitationAsync(client, group.Id, "resend@localhost");
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsync(
            $"/api/v1/groups/{group.Id}/invitations/{invitation.Id}/resend", null, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RevokeInvitation_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var invitation = await CreateInvitationAsync(client, group.Id, "revoke@localhost");
        await ArchiveAsync(client, group.Id);

        var response = await client.DeleteAsync(
            $"/api/v1/groups/{group.Id}/invitations/{invitation.Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AcceptInvitation_ForArchivedGroup_Fails()
    {
        var ct = TestContext.Current.CancellationToken;
        var adminClient = await CreateAuthenticatedClientAsync();
        var group = await adminClient.CreateGroupAsync();
        await CreateInvitationAsync(adminClient, group.Id, "archived-accept@localhost");
        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, "archived-accept@localhost");
        await ArchiveAsync(adminClient, group.Id);

        var response = await Client.PostAsJsonAsync("/api/v1/invitations/accept", new
        {
            token,
            firstName = "Archived",
            lastName = "User",
            password = "StrongPass1!",
            confirmPassword = "StrongPass1!",
        }, ct);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await CountMembershipsAsync("archived-accept@localhost"));
    }

    [Fact]
    public async Task ValidateInvitation_ForArchivedGroup_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var adminClient = await CreateAuthenticatedClientAsync();
        var group = await adminClient.CreateGroupAsync();
        await CreateInvitationAsync(adminClient, group.Id, "archived-validate@localhost");
        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, "archived-validate@localhost");
        await ArchiveAsync(adminClient, group.Id);

        var response = await Client.GetAsync(
            $"/api/v1/invitations/validate?token={Uri.EscapeDataString(token)}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AcceptInvitation_ForDeletedGroup_Fails()
    {
        var ct = TestContext.Current.CancellationToken;
        var adminClient = await CreateAuthenticatedClientAsync();
        var group = await adminClient.CreateGroupAsync();
        await CreateInvitationAsync(adminClient, group.Id, "deleted-accept@localhost");
        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, "deleted-accept@localhost");
        await adminClient.DeleteAsync($"/api/v1/groups/{group.Id}", ct);

        var response = await Client.PostAsJsonAsync("/api/v1/invitations/accept", new
        {
            token,
            firstName = "Deleted",
            lastName = "User",
            password = "StrongPass1!",
            confirmPassword = "StrongPass1!",
        }, ct);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await CountMembershipsAsync("deleted-accept@localhost"));
    }

    [Fact]
    public async Task AcceptInvitation_DoesNotJoinOtherArchivedGroups()
    {
        var ct = TestContext.Current.CancellationToken;
        var adminClient = await CreateAuthenticatedClientAsync();
        var active = await adminClient.CreateGroupAsync("Active");
        var archived = await adminClient.CreateGroupAsync("Archived");

        await CreateInvitationAsync(adminClient, archived.Id, "multi@localhost");
        await ArchiveAsync(adminClient, archived.Id);
        await CreateInvitationAsync(adminClient, active.Id, "multi@localhost");
        var token = await NotificationTestExtensions
            .ExtractTokenFromFirstNotificationAsync(Factory.Services, "multi@localhost");

        var response = await Client.PostAsJsonAsync("/api/v1/invitations/accept", new
        {
            token,
            firstName = "Multi",
            lastName = "User",
            password = "StrongPass1!",
            confirmPassword = "StrongPass1!",
        }, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await CountMembershipsAsync("multi@localhost"));
    }

    [Fact]
    public async Task PendingInvitations_ExcludeArchivedGroups()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await CreateInvitationAsync(client, group.Id, "pending@localhost");
        await ArchiveAsync(client, group.Id);

        var body = await client.GetFromJsonAsync<ApiResponseDto<List<InvitationDto>>>(
            $"/api/v1/groups/{group.Id}/invitations", ct);

        Assert.Empty(body!.Data!);
    }

    private static async Task<InvitationDto> CreateInvitationAsync(
        HttpClient client, string groupId, string email)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await client.PostAsJsonAsync($"/api/v1/groups/{groupId}/invitations",
            new { email }, ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponseDto<SendInvitationResponseDto>>(ct);
        return body!.Data!.Invitation!;
    }

    private async Task<int> CountMembershipsAsync(string email)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.GroupMembers.CountAsync(gm =>
            gm.User.Email == email && gm.DeletedAt == null,
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AnalyzeImport_OnArchivedGroup_Returns403()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);

        var response = await ImportTestHelpers.AnalyzeAsync(client, group.Id, "date,title,amount\n2026-01-01,x,1\n");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        // Proves the localizer resolves its resource instead of echoing the key.
        Assert.Contains("This group is archived", await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartImport_OnArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var importId = await SeedImportAsync(group.Id);
        await ArchiveAsync(client, group.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/imports", new
        {
            importId,
            userMappings = new Dictionary<string, string>(),
            categoryMappings = new Dictionary<int, int>(),
            paymentModeMappings = new Dictionary<int, int>(),
            aliasMappings = new Dictionary<string, string>(),
        }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ImportProcessingJob_SkipsArchivedGroup()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var importId = await SeedImportAsync(group.Id);
        await ArchiveAsync(client, group.Id);

        using var scope = Factory.Services.CreateScope();
        await ImportTestHelpers.RunImportJobAsync(scope.ServiceProvider, importId, ImportType.SplitDuo);

        var (status, error, expenses) = await ReadImportOutcomeAsync(importId);
        Assert.Equal(ImportStatus.Failed, status);
        Assert.Contains("archived or deleted", error);
        Assert.Equal(0, expenses);
    }

    [Fact]
    public async Task ImportProcessingJob_SkipsDeletedGroup()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var importId = await SeedImportAsync(group.Id);
        await client.DeleteAsync($"/api/v1/groups/{group.Id}", TestContext.Current.CancellationToken);

        using var scope = Factory.Services.CreateScope();
        await ImportTestHelpers.RunImportJobAsync(scope.ServiceProvider, importId, ImportType.SplitDuo);

        var (status, error, expenses) = await ReadImportOutcomeAsync(importId);
        Assert.Equal(ImportStatus.Failed, status);
        Assert.Contains("archived or deleted", error);
        Assert.Equal(0, expenses);
    }

    /// <summary>Seeds a Pending import owned by the admin for the group; returns its API Guid.</summary>
    private async Task<string> SeedImportAsync(string groupId)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = await db.Groups.FirstAsync(g => g.Guid.ToString() == groupId, ct);
        var admin = await db.Users.FirstAsync(u => u.Email == "admin@splitduo.local", ct);

        var import = new Import
        {
            GroupId = group.Id,
            UserId = admin.Id,
            FileName = "seed.csv",
            FileHash = Guid.NewGuid().ToString("N"),
            ImportDate = JobToday,
            ImportTypeId = (int)ImportType.SplitDuo,
            StatusId = (int)ImportStatus.Pending,
            TempFile = [1, 2, 3],
        };
        db.Imports.Add(import);
        await db.SaveChangesAsync(ct);
        return import.Guid.ToString();
    }

    private async Task<(ImportStatus status, string error, int expenses)> ReadImportOutcomeAsync(string importGuid)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var import = await db.Imports.IgnoreQueryFilters()
            .FirstAsync(i => i.Guid.ToString() == importGuid, ct);
        var expenses = await db.Expenses.IgnoreQueryFilters().CountAsync(e => e.GroupId == import.GroupId, ct);
        return ((ImportStatus)import.StatusId, import.ErrorDetails, expenses);
    }

    [Fact]
    public async Task RecurringGeneration_SkipsArchivedGroup_AndResumesAfterUnarchive()
    {
        var (client, groupId, _) = await CreateWeeklyTemplateAsync(JobToday);

        await ArchiveAsync(client, groupId);
        await RunRecurringJobAsync();
        Assert.Equal((0, 0), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));

        // Same skip semantics as a resume: the unarchive day itself is not owed.
        await UnarchiveAsync(client, groupId);
        await RunRecurringJobAsync();
        Assert.Equal((0, 0), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));

        AdvanceTime(TimeSpan.FromDays(7));
        await RunRecurringJobAsync();
        Assert.Equal((1, 1), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));
    }

    [Fact]
    public async Task Unarchive_AfterLongArchive_CreatesNothingForTheGap_AndContinuesAtNextOccurrence()
    {
        var (client, groupId, _) = await CreateWeeklyTemplateAsync(JobToday);
        await RunRecurringJobAsync();
        await ArchiveAsync(client, groupId);

        AdvanceTime(TimeSpan.FromDays(70));
        await RunRecurringJobAsync();
        client = await CreateAuthenticatedClientAsync();
        await UnarchiveAsync(client, groupId);
        var unarchiveDay = JobToday;
        await RunRecurringJobAsync();
        Assert.Equal((1, 1), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));

        AdvanceTime(TimeSpan.FromDays(7));
        await RunRecurringJobAsync();

        Assert.Equal((2, 2), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));
        Assert.Equal(unarchiveDay.AddDays(7), (await InstancePeriodsAsync()).Last());
    }

    [Fact]
    public async Task Unarchive_DoesNotResurrectAnEndedTemplate()
    {
        var (client, groupId, _) = await CreateWeeklyTemplateAsync(JobToday.AddDays(-28), JobToday.AddDays(-7));

        await ArchiveAsync(client, groupId);
        await UnarchiveAsync(client, groupId);
        await RunRecurringJobAsync();

        Assert.Equal((0, 0), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));
    }

    [Fact]
    public async Task Unarchive_OfActiveGroup_DoesNotSkipDuePeriods()
    {
        var (client, groupId, templateId) = await CreateWeeklyTemplateAsync(JobToday);

        var response = await UnarchiveAsync(client, groupId);
        await RunRecurringJobAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await ResumeFromAsync(templateId));
        Assert.Equal((1, 1), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));
    }

    [Fact]
    public async Task Unarchive_LeavesPausedTemplatePaused_AndItsBackfillChoiceWorking()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, groupId, templateId) = await CreateWeeklyTemplateAsync(JobToday);
        var templateUrl = $"/api/v1/groups/{groupId}/recurring-expenses/{templateId}";
        await client.PostAsJsonAsync($"{templateUrl}/toggle-active", new { isActive = false }, ct);
        await ArchiveAsync(client, groupId);
        AdvanceTime(TimeSpan.FromDays(14));
        client = await CreateAuthenticatedClientAsync();

        await UnarchiveAsync(client, groupId);
        await RunRecurringJobAsync();
        Assert.Null(await ResumeFromAsync(templateId));
        Assert.Equal((0, 0), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));

        var resume = await client.PostAsJsonAsync($"{templateUrl}/resume", new { strategy = "backfill" }, ct);
        resume.EnsureSuccessStatusCode();
        await RunRecurringJobAsync();
        Assert.Equal((3, 3), await RecurringTestHelpers.CountRecurringRowsAsync(Factory.Services));
    }

    [Theory]
    [InlineData(0, 60)] // a later watermark is kept
    [InlineData(30, null)] // a template anchored in the future has missed nothing
    public async Task Unarchive_NeverMovesResumeFromBackwardsOrTouchesFutureTemplates(
        int anchorOffset, int? resumeFromOffset)
    {
        var (client, groupId, templateId) = await CreateWeeklyTemplateAsync(JobToday.AddDays(anchorOffset));
        DateOnly? resumeFrom = resumeFromOffset is { } days ? JobToday.AddDays(days) : null;
        await SetResumeFromAsync(templateId, resumeFrom);
        await ArchiveAsync(client, groupId);

        await UnarchiveAsync(client, groupId);

        Assert.Equal(resumeFrom, await ResumeFromAsync(templateId));
    }

    private async Task<(HttpClient client, string groupId, string templateId)> CreateWeeklyTemplateAsync(
        DateOnly anchor, DateOnly? endDate = null)
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var template = await client.CreateTemplateAsync(group.Id, admin.Id,
            new[] { new { userId = admin.Id, splitAmount = 100m } }, anchor, endDate: endDate);
        return (client, group.Id, template.Id);
    }

    private async Task<List<DateOnly>> InstancePeriodsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.RecurringExpenseInstances
            .Select(i => i.PeriodDate)
            .Order()
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<DateOnly?> ResumeFromAsync(string templateId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.RecurringExpenseTemplates
            .FirstAsync(t => t.Guid.ToString() == templateId, TestContext.Current.CancellationToken);
        return template.ResumeFrom;
    }

    private async Task SetResumeFromAsync(string templateId, DateOnly? resumeFrom)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.RecurringExpenseTemplates
            .FirstAsync(t => t.Guid.ToString() == templateId, ct);
        template.ResumeFrom = resumeFrom;
        await db.SaveChangesAsync(ct);
    }

    [Fact]
    public async Task RecurringReconciliation_DoesNotPauseTemplateOfArchivedGroup()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var admin = await client.GetCurrentUserAsync();
        var template = await client.CreateTemplateAsync(group.Id, admin.Id,
            new[] { new { userId = admin.Id, splitAmount = 100m } }, JobToday);
        await SeedPendingInstanceAsync(template.Id, RecurringExpenseInstanceStatus.AutoPublished);
        await ArchiveAsync(client, group.Id);

        await RunRecurringJobAsync();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.RecurringExpenseTemplates
            .FirstAsync(t => t.Guid.ToString() == template.Id,
                TestContext.Current.CancellationToken);
        Assert.True(stored.IsActive);
        Assert.Null(stored.PausedReason);
    }

    private async Task RunRecurringJobAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var job = new SplitDuo.Core.Services.BackgroundJobs.RecurringExpenseGenerationJob(
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<
                SplitDuo.Core.Services.BackgroundJobs.RecurringExpenseGenerationJob>>(),
            sp.GetRequiredService<IUnitOfWork>(),
            Factory.TimeProvider,
            sp.GetRequiredService<SplitDuo.Core.Caching.ICacheInvalidator>(),
            sp.GetRequiredService<SplitDuo.Core.Services.Expenses.IExpenseCreationService>(),
            sp.GetRequiredService<SplitDuo.Core.Services.IPushNotificationService>());
        await job.Execute(NSubstitute.Substitute.For<Quartz.IJobExecutionContext>());
    }

    [Fact]
    public async Task UpdateArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);

        var response = await client.PutAsJsonAsync($"/api/v1/groups/{group.Id}",
            new { name = "Renamed" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AddMemberToArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);
        var email = await TestDbSeeder.SeedUserAsync(Factory.Services,
            "late@localhost", "changeme123", "Late", "Joiner");

        var response = await client.PostAsJsonAsync($"/api/v1/groups/{group.Id}/members",
            new { userEmail = email, role = "member" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RemoveMemberFromArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var (adminClient, groupId, _, user2Id) = await SetupGroupWithTwoMembersAsync();
        await ArchiveAsync(adminClient, groupId);

        var response = await adminClient.DeleteAsync(
            $"/api/v1/groups/{groupId}/members/{user2Id}", ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangeRoleInArchivedGroup_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var (adminClient, groupId, _, user2Id) = await SetupGroupWithTwoMembersAsync();
        await ArchiveAsync(adminClient, groupId);

        var response = await adminClient.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/members/{user2Id}/role", new { role = "admin" }, ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_Default_ExcludesArchived()
    {
        var client = await CreateAuthenticatedClientAsync();
        var active = await client.CreateGroupAsync("Active group");
        var archived = await client.CreateGroupAsync("Archived group");
        await ArchiveAsync(client, archived.Id);

        var body = await client.GetFromJsonAsync<ApiResponseDto<List<GroupDto>>>(
            "/api/v1/groups", TestContext.Current.CancellationToken);

        var ids = body!.Data!.Select(g => g.Id).ToList();
        Assert.Contains(active.Id, ids);
        Assert.DoesNotContain(archived.Id, ids);
    }

    [Fact]
    public async Task List_StatusArchived_ReturnsOnlyArchived()
    {
        var client = await CreateAuthenticatedClientAsync();
        var active = await client.CreateGroupAsync("Active group");
        var archived = await client.CreateGroupAsync("Archived group");
        await ArchiveAsync(client, archived.Id);

        var body = await client.GetFromJsonAsync<ApiResponseDto<List<GroupDto>>>(
            "/api/v1/groups?status=archived", TestContext.Current.CancellationToken);

        var groups = body!.Data!;
        Assert.Single(groups);
        Assert.Equal(archived.Id, groups[0].Id);
        Assert.Equal("archived", groups[0].Status);
        Assert.DoesNotContain(active.Id, groups.Select(g => g.Id));
    }

    [Fact]
    public async Task List_DeletedGroup_NeverAppears()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);
        await client.DeleteAsync($"/api/v1/groups/{group.Id}", TestContext.Current.CancellationToken);

        foreach (var url in new[] { "/api/v1/groups", "/api/v1/groups?status=archived" })
        {
            var body = await client.GetFromJsonAsync<ApiResponseDto<List<GroupDto>>>(
                url, TestContext.Current.CancellationToken);
            Assert.DoesNotContain(group.Id, body!.Data!.Select(g => g.Id));
        }
    }

    [Fact]
    public async Task List_InvalidStatus_Returns400()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/api/v1/groups?status=bogus",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UserStats_ExcludeArchivedGroups()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        await ArchiveAsync(client, group.Id);

        var body = await client.GetFromJsonAsync<ApiResponseDto<UserStatsDto>>(
            "/api/v1/users/me/stats", TestContext.Current.CancellationToken);

        Assert.Equal(0, body!.Data!.TotalGroups);
    }

    [Fact]
    public async Task Archive_DeletedGroup_Returns404()
    {
        var client = await CreateAuthenticatedClientAsync();
        var group = await client.CreateGroupAsync();
        var delete = await client.DeleteAsync($"/api/v1/groups/{group.Id}",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);

        var response = await ArchiveAsync(client, group.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
