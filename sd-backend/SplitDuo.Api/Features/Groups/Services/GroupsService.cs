using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using SplitDuo.Api.Features.Aliases.Services;
using SplitDuo.Api.Features.Common.Dto;
using SplitDuo.Api.Features.Groups.Dto;
using SplitDuo.Core.Common;
using SplitDuo.Core.Domain;
using SplitDuo.Core.Domain.Email;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Enums;
using SplitDuo.Core.Dto.Imports;
using SplitDuo.Core.Localization;
using SplitDuo.Core.Persistence;
using SplitDuo.Core.Services;
using SplitDuo.Core.Services.Recurring;

namespace SplitDuo.Api.Features.Groups.Services;

public interface IGroupsService
{
    Task<Result<List<GroupDto>>> GetUserGroupsAsync(Guid currentUserId, int? limit = null, string? status = null);
    Task<Result<GroupDto>> CreateGroupAsync(Guid currentUserId, CreateGroupRequestDto request);
    Task<Result<GroupDto>> GetGroupAsync(string groupId, Guid currentUserId);
    Task<Result<GroupDto>> UpdateGroupAsync(string groupId, Guid currentUserId, UpdateGroupRequestDto request);
    Task<Result> DeleteGroupAsync(string groupId, Guid currentUserId);
    Task<Result<GroupDto>> ArchiveGroupAsync(string groupId, Guid currentUserId);
    Task<Result<GroupDto>> UnarchiveGroupAsync(string groupId, Guid currentUserId);
    Task<Result<List<GroupMemberDto>>> GetGroupMembersAsync(string groupId, Guid currentUserId);

    Task<Result<GroupMemberDto>> AddGroupMemberAsync(string groupId, Guid currentUserId,
        AddGroupMemberRequestDto request);

    Task<Result> RemoveGroupMemberAsync(string groupId, string userId, Guid currentUserId);

    Task<Result<GroupMemberDto>> ChangeMemberRoleAsync(string groupId, string userId, Guid currentUserId,
        UpdateGroupMemberRoleRequestDto request);

    Task<Result<PaginatedResponseDto<ImportStatusDto>>> GetGroupImportsAsync(
        string groupId,
        Guid currentUserId,
        int page = 1,
        int limit = 20);

    Task<Result<ImportStatusDto>> GetImportStatusAsync(Guid importId, Guid currentUserId);
}

public class GroupsService(
    IUnitOfWork unitOfWork,
    INotificationService notificationService,
    IEmailTemplateProvider emailTemplateProvider,
    TimeProvider timeProvider,
    IStringLocalizer<GroupsService> loc) : IGroupsService
{
    public async Task<Result<List<GroupDto>>> GetUserGroupsAsync(Guid currentUserId, int? limit = null,
        string? status = null)
    {
        var parsedStatus = GroupListStatus.Active;
        if (!string.IsNullOrWhiteSpace(status)
            && (!Enum.TryParse(status, ignoreCase: true, out parsedStatus) || !Enum.IsDefined(parsedStatus)))
            return Result<List<GroupDto>>.BadRequest(loc["InvalidGroupStatus"]);

        var user = await unitOfWork.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<List<GroupDto>>.Unauthorized(loc["UserNotFound"]);

        IQueryable<GroupMember> membershipQuery = unitOfWork.GroupMembers
            .AsNoTracking()
            .Where(gm => gm.UserId == user.Id && gm.DeletedAt == null);

        membershipQuery = parsedStatus == GroupListStatus.Archived
            ? membershipQuery.Where(gm => gm.Group.ArchivedAt != null)
            : membershipQuery.Where(gm => gm.Group.ArchivedAt == null);

        var allGroups = await membershipQuery
            .Include(gm => gm.Group)
            .ThenInclude(g => g.CreatedByUser)
            .Where(gm => gm.Group.DeletedAt == null)
            .Select(gm => new
            {
                Group = gm.Group,
                MemberCount = unitOfWork.GroupMembers.Count(m => m.GroupId == gm.Group.Id && m.DeletedAt == null)
            })
            .ToListAsync();

        var allGroupIds = allGroups.Select(ug => ug.Group.Id).ToList();

        var lastActivityByGroup = await unitOfWork.Expenses
            .AsNoTracking()
            .Where(e => allGroupIds.Contains(e.GroupId) && e.DeletedAt == null)
            .GroupBy(e => e.GroupId)
            .Select(g => new { GroupId = g.Key, LastActivity = g.Max(e => e.CreatedAt) })
            .ToDictionaryAsync(x => x.GroupId, x => x.LastActivity);

        var userGroups = allGroups
            .OrderByDescending(ug => lastActivityByGroup.GetValueOrDefault(ug.Group.Id, 0L))
            .Take(limit ?? allGroups.Count)
            .ToList();

        var groupIds = userGroups.Select(ug => ug.Group.Id).ToList();

        // Split groups into individual-mode and alias-mode for balance computation.
        // For individual-mode groups: use the existing per-user ExpenseSplit aggregation.
        // For alias-mode groups: find the user's alias, then compute the alias's net balance
        // (TotalPaid = sum of expenses paid by any member of the alias; TotalOwed = sum of
        // ExpenseAliasSplit.SplitAmount for that alias). The user's NetBalance is their alias's
        // net balance — this represents what the user's subgroup is owed/owes, which is the
        // actionable figure for the user (intra-alias settlement is out of scope).
        var individualGroupIds = userGroups.Where(ug => !ug.Group.UseAliases).Select(ug => ug.Group.Id).ToList();
        var aliasGroupIds = userGroups.Where(ug => ug.Group.UseAliases).Select(ug => ug.Group.Id).ToList();

        // Per-user balances for individual-mode groups (existing logic)
        var paidByGroup = individualGroupIds.Count > 0
            ? await unitOfWork.Expenses
                .AsNoTracking()
                .Where(e => individualGroupIds.Contains(e.GroupId) && e.PaidBy == user.Id && e.DeletedAt == null)
                .GroupBy(e => e.GroupId)
                .Select(g => new { GroupId = g.Key, Total = g.Sum(e => e.Amount) })
                .ToDictionaryAsync(x => x.GroupId, x => x.Total)
            : new Dictionary<int, decimal>();

        var splitByGroup = individualGroupIds.Count > 0
            ? await unitOfWork.ExpenseSplits
                .AsNoTracking()
                .Where(es => es.UserId == user.Id)
                .Join(unitOfWork.Expenses.AsNoTracking().Where(e => e.DeletedAt == null),
                    es => es.ExpenseId, e => e.Id,
                    (es, e) => new { e.GroupId, es.SplitAmount })
                .Where(x => individualGroupIds.Contains(x.GroupId))
                .GroupBy(x => x.GroupId)
                .Select(g => new { GroupId = g.Key, Total = g.Sum(x => x.SplitAmount) })
                .ToDictionaryAsync(x => x.GroupId, x => x.Total)
            : new Dictionary<int, decimal>();

        // Alias-level balances for alias-mode groups
        // First, find the user's alias in each alias-mode group
        var userMemberships = await unitOfWork.GroupMembers
            .AsNoTracking()
            .Where(gm => aliasGroupIds.Contains(gm.GroupId) && gm.UserId == user.Id && gm.DeletedAt == null)
            .Select(gm => new { gm.GroupId, gm.AliasId })
            .ToListAsync();

        var userAliasByGroup = userMemberships
            .Where(x => x.AliasId != null)
            .ToDictionary(x => x.GroupId, x => x.AliasId!.Value);

        // TotalPaid per alias: sum of Expense.Amount where Expense.PaidByAliasId == aliasId
        // (with fallback to current-membership for null PaidByAliasId — backward compat).
        // Single SQL query: LEFT JOIN group_members to resolve the payer's current alias,
        // COALESCE(paid_by_alias_id, gm.alias_id), GROUP BY (group_id, alias_id).
        // Invariant: one membership per user per group (no fan-out from the LEFT JOIN).
        var aliasPaidByGroup = aliasGroupIds.Count > 0
            ? await unitOfWork.Expenses
                .AsNoTracking()
                .Where(e => aliasGroupIds.Contains(e.GroupId) && e.DeletedAt == null)
                .GroupJoin(unitOfWork.GroupMembers.AsNoTracking()
                        .Where(gm => gm.DeletedAt == null && gm.AliasId != null),
                    e => new { e.GroupId, UserId = e.PaidBy },
                    gm => new { gm.GroupId, gm.UserId },
                    (e, gms) => new { Expense = e, Memberships = gms })
                .SelectMany(x => x.Memberships.DefaultIfEmpty(), (x, gm) => new
                {
                    x.Expense.GroupId,
                    // gm is null for unmatched expenses; the ?? short-circuits, so gm!.AliasId
                    // is only evaluated when gm != null (null-forgiving is erased at compile time).
                    AliasId = (int?)(x.Expense.PaidByAliasId ?? gm!.AliasId),
                    x.Expense.Amount
                })
                .Where(x => x.AliasId != null)
                .GroupBy(x => new { x.GroupId, x.AliasId })
                .Select(g => new { g.Key.GroupId, g.Key.AliasId, Total = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => (x.GroupId, x.AliasId!.Value), x => x.Total)
            : new Dictionary<(int GroupId, int AliasId), decimal>();

        // TotalOwed per alias: sum of ExpenseAliasSplit.SplitAmount for that alias
        var aliasSplitByGroup = aliasGroupIds.Count > 0
            ? await unitOfWork.ExpenseAliasSplits
                .AsNoTracking()
                .Join(unitOfWork.Expenses.AsNoTracking().Where(e => aliasGroupIds.Contains(e.GroupId) && e.DeletedAt == null),
                    eas => eas.ExpenseId, e => e.Id,
                    (eas, e) => new { e.GroupId, eas.AliasId, eas.SplitAmount })
                .GroupBy(x => new { x.GroupId, x.AliasId })
                .Select(g => new { g.Key.GroupId, g.Key.AliasId, Total = g.Sum(x => x.SplitAmount) })
                .ToDictionaryAsync(x => (x.GroupId, x.AliasId), x => x.Total)
            : new Dictionary<(int GroupId, int AliasId), decimal>();

        var groupDtos = userGroups.Select(ug =>
        {
            decimal netBalance;

            if (ug.Group.UseAliases)
            {
                // Alias-mode: user's NetBalance = their alias's net balance
                if (userAliasByGroup.TryGetValue(ug.Group.Id, out var aliasId))
                {
                    var totalPaid = aliasPaidByGroup.GetValueOrDefault((ug.Group.Id, aliasId), 0m);
                    var totalOwed = aliasSplitByGroup.GetValueOrDefault((ug.Group.Id, aliasId), 0m);
                    netBalance = totalPaid - totalOwed;
                }
                else
                {
                    netBalance = 0m;
                }
            }
            else
            {
                // Individual-mode: existing per-user computation
                netBalance = paidByGroup.GetValueOrDefault(ug.Group.Id, 0m)
                             - splitByGroup.GetValueOrDefault(ug.Group.Id, 0m);
            }

            var groupDto = MapGroup(ug.Group, ug.MemberCount);
            groupDto.NetBalance = netBalance;
            return groupDto;
        }).ToList();

        return Result<List<GroupDto>>.Success(groupDtos);
    }

    public async Task<Result<GroupDto>> CreateGroupAsync(Guid currentUserId, CreateGroupRequestDto request)
    {
        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<GroupDto>.Unauthorized(loc["UserNotFound"]);

        var group = new Group
        {
            Name = request.Name,
            Description = request.Description,
            CreatedBy = user.Id,
            CreatedByUser = user,
            UseAliases = request.UseAliases,
        };

        var creatorMember = new GroupMember
        {
            UserId = user.Id,
            Role = GroupRole.Admin,
            PersonSlot = PersonSlotHelper.FirstSlot
        };

        group.GroupMembers.Add(creatorMember);

        // If alias mode is enabled, auto-create a singleton alias for the creator.
        // Uses navigation relationships so EF fixup assigns the FKs on save
        // (group.Id is 0 until SaveChangesAsync; setting GroupId/AliasId directly would violate FKs).
        if (request.UseAliases)
        {
            var singletonName = await AliasNamingHelper.GenerateUniqueSingletonNameAsync(
                unitOfWork, group.Id, user);

            var singletonAlias = new Alias
            {
                Name = singletonName,
                IsSingleton = true
            };

            group.Aliases.Add(singletonAlias);
            creatorMember.Alias = singletonAlias;
        }

        unitOfWork.Groups.Add(group);

        return Result<GroupDto>.Success(MapGroup(group, group.GroupMembers.Count));
    }

    public async Task<Result<GroupDto>> GetGroupAsync(string groupId, Guid currentUserId)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<GroupDto>.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<GroupDto>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .Include(g => g.CreatedByUser)
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<GroupDto>.NotFound(loc["GroupNotFound"]);

        // Check if user is member of the group
        var isMember = await unitOfWork.GroupMembers
            .AnyAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (!isMember)
            return Result<GroupDto>.Forbidden(loc["AccessNotAllowed"]);

        var memberCount = await unitOfWork.GroupMembers
            .CountAsync(gm => gm.GroupId == group.Id && gm.DeletedAt == null);

        return Result<GroupDto>.Success(MapGroup(group, memberCount));
    }

    public async Task<Result<GroupDto>> UpdateGroupAsync(string groupId, Guid currentUserId,
        UpdateGroupRequestDto request)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<GroupDto>.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<GroupDto>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .Include(g => g.CreatedByUser)
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<GroupDto>.NotFound(loc["GroupNotFound"]);

        // Check if user is admin of the group
        var groupMember = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (groupMember == null)
            return Result<GroupDto>.Forbidden(loc["AccessNotAllowed"]);

        if (groupMember.Role != GroupRole.Admin)
            return Result<GroupDto>.Forbidden(loc["OnlyAdminsCanUpdateGroup"]);

        if (!group.IsWritable())
            return Result<GroupDto>.Forbidden(loc["GroupArchived"]);

        // Update group properties
        // UseAliases is immutable — the DTO (UpdateGroupRequestDto) intentionally has no
        // UseAliases field, so JSON deserialization drops any client-supplied value.
        if (!string.IsNullOrWhiteSpace(request.Name))
            group.Name = request.Name;

        if (request.Description != null)
            group.Description = request.Description;

        var memberCount = await unitOfWork.GroupMembers
            .CountAsync(gm => gm.GroupId == group.Id && gm.DeletedAt == null);

        return Result<GroupDto>.Success(MapGroup(group, memberCount));
    }

    public async Task<Result> DeleteGroupAsync(string groupId, Guid currentUserId)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result.NotFound(loc["GroupNotFound"]);

        // Check if user is admin of the group
        var groupMember = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (groupMember == null)
            return Result.Forbidden(loc["AccessNotAllowed"]);

        if (groupMember.Role != GroupRole.Admin)
            return Result.Forbidden(loc["OnlyAdminsCanDeleteGroup"]);

        // Soft delete the group
        group.DeletedAt = timeProvider.GetUtcNow().ToUnixTimeSeconds();

        // Soft delete all group members and notify non-deleters
        var members = await unitOfWork.GroupMembers
            .Where(gm => gm.GroupId == group.Id && gm.DeletedAt == null)
            .Include(gm => gm.User)
            .ToListAsync();

        foreach (var member in members)
        {
            member.DeletedAt = timeProvider.GetUtcNow().ToUnixTimeSeconds();

            if (member.UserId == user.Id) continue;

            // Use the recipient's UiLanguage for the email (AC-005).
            var memberLanguage = SupportedLanguages.Normalize(member.User.Settings.UiLanguage);
            await notificationService.EnqueueAsync(emailTemplateProvider.Render(new GroupDeletedModel
            {
                To = member.User.Email, RecipientFirstName = member.User.FirstName,
                DeletedByFirstName = user.FirstName, DeletedByLastName = user.LastName,
                GroupName = group.Name
            }, memberLanguage));
        }

        return Result.Success();
    }

    public async Task<Result<GroupDto>> ArchiveGroupAsync(string groupId, Guid currentUserId)
    {
        var loaded = await LoadGroupForAdminAsync(groupId, currentUserId, loc["OnlyAdminsCanArchiveGroup"]);
        if (loaded.IsFailure) return loaded.MapTo<GroupDto>();

        var (group, memberCount) = loaded.Value!;

        // Idempotent: re-archiving must not move the timestamp.
        group.ArchivedAt ??= timeProvider.GetUtcNow().ToUnixTimeSeconds();

        return Result<GroupDto>.Success(MapGroup(group, memberCount));
    }

    public async Task<Result<GroupDto>> UnarchiveGroupAsync(string groupId, Guid currentUserId)
    {
        var loaded = await LoadGroupForAdminAsync(groupId, currentUserId, loc["OnlyAdminsCanArchiveGroup"]);
        if (loaded.IsFailure) return loaded.MapTo<GroupDto>();

        var (group, memberCount) = loaded.Value!;

        // Unarchiving an active group must not touch its templates: moving their watermark
        // would drop periods that are simply due.
        if (group.ArchivedAt != null)
        {
            await SkipRecurringPeriodsMissedWhileArchivedAsync(group);
            group.ArchivedAt = null;
        }

        return Result<GroupDto>.Success(MapGroup(group, memberCount));
    }

    /// <summary>
    /// Moves each active template's watermark past today, so the job does not backfill the time
    /// the group spent archived. The watermark cannot express a gap, so the rare period that was
    /// due before archiving but never generated is skipped too: recording such periods here
    /// also resurrected templates that had already ended. Paused templates are left for their
    /// owner's own resume choice.
    /// </summary>
    private async Task SkipRecurringPeriodsMissedWhileArchivedAsync(Group group)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var templates = await unitOfWork.RecurringExpenseTemplates
            // A template anchored in the future has missed nothing.
            .Where(t => t.GroupId == group.Id && t.IsActive && t.DeletedAt == null && t.AnchorDate <= today)
            .ToListAsync();

        foreach (var template in templates)
        {
            var skipBoundary = RecurringSchedule.ComputeSkipBoundary(template, today);
            // Never move backwards: an earlier skip may already reach further ahead.
            if (template.ResumeFrom is null || template.ResumeFrom < skipBoundary)
                template.ResumeFrom = skipBoundary;
        }
    }

    /// <summary>
    /// Shared guard for archive/unarchive: resolves the caller, the group and their admin
    /// membership. Failures are mapped by the caller; the tuple carries what the DTO needs.
    /// </summary>
    private async Task<Result<(Group Group, int MemberCount)>> LoadGroupForAdminAsync(
        string groupId, Guid currentUserId, string adminOnlyMessage)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<(Group, int)>.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<(Group, int)>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .Include(g => g.CreatedByUser)
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<(Group, int)>.NotFound(loc["GroupNotFound"]);

        var groupMember = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (groupMember == null)
            return Result<(Group, int)>.Forbidden(loc["AccessNotAllowed"]);

        if (groupMember.Role != GroupRole.Admin)
            return Result<(Group, int)>.Forbidden(adminOnlyMessage);

        var memberCount = await unitOfWork.GroupMembers
            .CountAsync(gm => gm.GroupId == group.Id && gm.DeletedAt == null);

        return Result<(Group, int)>.Success((group, memberCount));
    }

    private static GroupDto MapGroup(Group group, int memberCount) => new()
    {
        Id = group.Guid.ToString(),
        OriginalId = group.Id,
        Name = group.Name,
        Description = group.Description,
        CreatedByUserId = group.CreatedByUser?.Guid.ToString() ?? "",
        MemberCount = memberCount,
        CreatedAt = group.CreatedAt,
        UpdatedAt = group.UpdatedAt,
        UseAliases = group.UseAliases,
        AliasSetupFinalized = group.AliasSetupFinalized,
        Status = group.Status.ToString().ToLowerInvariant(),
        ArchivedAt = group.ArchivedAt
    };

    public async Task<Result<List<GroupMemberDto>>> GetGroupMembersAsync(string groupId, Guid currentUserId)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<List<GroupMemberDto>>.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<List<GroupMemberDto>>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<List<GroupMemberDto>>.NotFound(loc["GroupNotFound"]);

        // Check if user is member of the group
        var isMember = await unitOfWork.GroupMembers
            .AnyAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (!isMember)
            return Result<List<GroupMemberDto>>.Forbidden(loc["AccessNotAllowed"]);

        var members = await unitOfWork.GroupMembers
            .Where(gm => gm.GroupId == group.Id && gm.DeletedAt == null)
            .Include(gm => gm.User)
            .Where(gm => gm.User.DeletedAt == null)
            .OrderBy(gm => gm.CreatedAt)
            .ToListAsync();

        var memberUserIds = members.Select(m => m.User.Id).ToList();
        var avatarUserIds = await unitOfWork.UserAvatars
            .Where(a => memberUserIds.Contains(a.UserId))
            .Select(a => a.UserId)
            .ToHashSetAsync();

        var memberDtos = members.Select(member => new GroupMemberDto
        {
            GroupId = group.Guid.ToString(),
            UserId = member.User.Guid.ToString(),
            User = new UserInfoDto
            {
                Id = member.User.Guid.ToString(),
                Email = member.User.Email,
                FirstName = member.User.FirstName,
                LastName = member.User.LastName,
                HasAvatar = avatarUserIds.Contains(member.User.Id)
            },
            Role = member.Role.ToString().ToLowerInvariant(),
            JoinedAt = member.CreatedAt,
            PersonSlot = member.PersonSlot
        }).ToList();

        return Result<List<GroupMemberDto>>.Success(memberDtos);
    }

    public async Task<Result<GroupMemberDto>> AddGroupMemberAsync(string groupId, Guid currentUserId,
        AddGroupMemberRequestDto request)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<GroupMemberDto>.BadRequest(loc["InvalidGroupIdFormat"]);

        var currentUser = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (currentUser == null)
            return Result<GroupMemberDto>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<GroupMemberDto>.NotFound(loc["GroupNotFound"]);

        // Check if current user is admin of the group
        var currentUserMembership = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == currentUser.Id && gm.DeletedAt == null);

        if (currentUserMembership == null)
            return Result<GroupMemberDto>.Forbidden(loc["AccessNotAllowed"]);

        if (currentUserMembership.Role != GroupRole.Admin)
            return Result<GroupMemberDto>.Forbidden(loc["OnlyAdminsCanAddMembers"]);

        if (!group.IsWritable())
            return Result<GroupMemberDto>.Forbidden(loc["GroupArchived"]);

        // Find user to be added
        var normalizedEmail = EmailNormalizer.Normalize(request.UserEmail);
        var userToAdd = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.DeletedAt == null);

        if (userToAdd == null)
            return Result<GroupMemberDto>.NotFound(loc["UserWithEmailNotFound"]);

        // Check if user is already a member
        var existingMembership = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == userToAdd.Id && gm.DeletedAt == null);

        if (existingMembership != null)
            return Result<GroupMemberDto>.Conflict(loc["UserAlreadyMember"]);

        // Parse role
        if (!Enum.TryParse<GroupRole>(request.Role, true, out var role))
            role = GroupRole.Member;

        var groupMember = new GroupMember
        {
            GroupId = group.Id,
            UserId = userToAdd.Id,
            Role = role,
            PersonSlot = await PersonSlotHelper.GetLowestFreeSlotAsync(unitOfWork, group.Id)
        };

        unitOfWork.GroupMembers.Add(groupMember);

        // If the group is alias-mode, auto-create a singleton alias for the new member.
        // This applies whether or not the group is finalized (REQ-007 / AC-012).
        // Uses navigation relationships so EF fixup assigns the FK on save
        // (singletonAlias.Id is 0 until SaveChangesAsync; setting AliasId directly would violate the FK).
        if (group.UseAliases)
        {
            var singletonName = await AliasNamingHelper.GenerateUniqueSingletonNameAsync(
                unitOfWork, group.Id, userToAdd);

            var singletonAlias = new Alias
            {
                GroupId = group.Id,
                Name = singletonName,
                IsSingleton = true
            };

            unitOfWork.Aliases.Add(singletonAlias);
            groupMember.Alias = singletonAlias;
        }

        var hasAvatar = await unitOfWork.UserAvatars.AnyAsync(a => a.UserId == userToAdd.Id);

        var memberDto = new GroupMemberDto
        {
            GroupId = group.Guid.ToString(),
            UserId = userToAdd.Guid.ToString(),
            User = new UserInfoDto
            {
                Id = userToAdd.Guid.ToString(),
                Email = userToAdd.Email,
                FirstName = userToAdd.FirstName,
                LastName = userToAdd.LastName,
                HasAvatar = hasAvatar
            },
            Role = role.ToString().ToLowerInvariant(),
            JoinedAt = groupMember.CreatedAt,
            PersonSlot = groupMember.PersonSlot
        };

        return Result<GroupMemberDto>.Success(memberDto);
    }

    public async Task<Result> RemoveGroupMemberAsync(string groupId, string userId, Guid currentUserId)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result.BadRequest(loc["InvalidGroupIdFormat"]);

        if (!Guid.TryParse(userId, out var userGuid))
            return Result.BadRequest(loc["InvalidUserIdFormat"]);

        var currentUser = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (currentUser == null)
            return Result.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result.NotFound(loc["GroupNotFound"]);

        var userToRemove = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == userGuid && u.DeletedAt == null);

        if (userToRemove == null)
            return Result.NotFound(loc["UserToRemoveNotFound"]);

        // Check if current user is admin of the group or removing themselves
        var currentUserMembership = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == currentUser.Id && gm.DeletedAt == null);

        if (currentUserMembership == null)
            return Result.Forbidden(loc["AccessNotAllowed"]);

        var membershipToRemove = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == userToRemove.Id && gm.DeletedAt == null);

        if (membershipToRemove == null)
            return Result.NotFound(loc["UserNotMemberOfGroup"]);

        // Allow user to remove themselves or admin to remove any member
        var canRemove = currentUser.Id == userToRemove.Id || currentUserMembership.Role == GroupRole.Admin;

        if (!canRemove)
            return Result.Forbidden(loc["RemoveMemberNotAllowed"]);

        if (!group.IsWritable())
            return Result.Forbidden(loc["GroupArchived"]);

        // Don't allow removing the only admin
        if (membershipToRemove.Role == GroupRole.Admin)
        {
            var adminCount = await unitOfWork.GroupMembers
                .CountAsync(gm => gm.GroupId == group.Id && gm.RoleId == (int)GroupRole.Admin && gm.DeletedAt == null);

            if (adminCount <= 1)
                return Result.Conflict(loc["CannotRemoveOnlyAdmin"]);
        }

        // Soft delete the membership
        membershipToRemove.DeletedAt = timeProvider.GetUtcNow().ToUnixTimeSeconds();

        // Handle alias side: if the member had an AliasId, clear it and check
        // if the alias now has zero non-deleted members (soft-delete it if so).
        // Historical ExpenseAliasSplit rows keep their AliasId (do not touch).
        if (membershipToRemove.AliasId != null)
        {
            var aliasId = membershipToRemove.AliasId.Value;
            membershipToRemove.AliasId = null;

            var remainingMemberCount = await unitOfWork.GroupMembers
                .CountAsync(gm => gm.GroupId == group.Id && gm.AliasId == aliasId && gm.DeletedAt == null);

            if (remainingMemberCount == 0)
            {
                var alias = await unitOfWork.Aliases
                    .FirstOrDefaultAsync(a => a.Id == aliasId && a.DeletedAt == null);

                if (alias != null)
                {
                    alias.DeletedAt = timeProvider.GetUtcNow().ToUnixTimeSeconds();
                }
            }
        }

        // Notify the removed user only if it's not a self-removal
        if (currentUser.Id != userToRemove.Id)
        {
            // Use the removed user's UiLanguage for the email (AC-005).
            var removedUserLanguage = SupportedLanguages.Normalize(userToRemove.Settings.UiLanguage);
            await notificationService.EnqueueAsync(emailTemplateProvider.Render(new GroupMemberRemovedModel
            {
                To = userToRemove.Email, RecipientFirstName = userToRemove.FirstName,
                RemovedByFirstName = currentUser.FirstName, RemovedByLastName = currentUser.LastName,
                GroupName = group.Name
            }, removedUserLanguage));
        }

        return Result.Success();
    }

    public async Task<Result<GroupMemberDto>> ChangeMemberRoleAsync(string groupId, string userId,
        Guid currentUserId, UpdateGroupMemberRoleRequestDto request)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<GroupMemberDto>.BadRequest(loc["InvalidGroupIdFormat"]);

        if (!Guid.TryParse(userId, out var userGuid))
            return Result<GroupMemberDto>.BadRequest(loc["InvalidUserIdFormat"]);

        if (!Enum.TryParse<GroupRole>(request.Role, true, out var newRole))
            return Result<GroupMemberDto>.BadRequest(loc["InvalidRoleValue"]);

        var currentUser = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (currentUser == null)
            return Result<GroupMemberDto>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<GroupMemberDto>.NotFound(loc["GroupNotFound"]);

        // Check if caller is a member of the group
        var callerMember = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == currentUser.Id && gm.DeletedAt == null);

        if (callerMember == null)
            return Result<GroupMemberDto>.Forbidden(loc["AccessNotAllowed"]);

        if (callerMember.Role != GroupRole.Admin)
            return Result<GroupMemberDto>.Forbidden(loc["OnlyAdminsCanChangeRoles"]);

        if (!group.IsWritable())
            return Result<GroupMemberDto>.Forbidden(loc["GroupArchived"]);

        // Find target user
        var targetUser = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == userGuid && u.DeletedAt == null);

        if (targetUser == null)
            return Result<GroupMemberDto>.NotFound(loc["UserNotFound"]);

        // Find target's membership
        var targetMember = await unitOfWork.GroupMembers
            .FirstOrDefaultAsync(gm => gm.GroupId == group.Id && gm.UserId == targetUser.Id && gm.DeletedAt == null);

        if (targetMember == null)
            return Result<GroupMemberDto>.NotFound(loc["UserNotMemberOfGroup"]);

        // Cannot change own role
        if (targetMember.UserId == callerMember.UserId)
            return Result<GroupMemberDto>.Forbidden(loc["CannotChangeOwnRole"]);

        // Already has this role
        if (targetMember.Role == newRole)
            return Result<GroupMemberDto>.BadRequest(loc["UserAlreadyHasRole"]);

        // Last-admin protection when demoting
        if (newRole == GroupRole.Member && targetMember.Role == GroupRole.Admin)
        {
            var adminCount = await unitOfWork.GroupMembers
                .CountAsync(gm => gm.GroupId == group.Id && gm.RoleId == (int)GroupRole.Admin && gm.DeletedAt == null);

            if (adminCount <= 1)
                return Result<GroupMemberDto>.Conflict(loc["CannotDemoteOnlyAdmin"]);
        }

        targetMember.Role = newRole;

        var hasAvatar = await unitOfWork.UserAvatars.AnyAsync(a => a.UserId == targetUser.Id);

        var memberDto = new GroupMemberDto
        {
            GroupId = group.Guid.ToString(),
            UserId = targetUser.Guid.ToString(),
            User = new UserInfoDto
            {
                Id = targetUser.Guid.ToString(),
                Email = targetUser.Email,
                FirstName = targetUser.FirstName,
                LastName = targetUser.LastName,
                HasAvatar = hasAvatar
            },
            Role = newRole.ToString().ToLowerInvariant(),
            JoinedAt = targetMember.CreatedAt,
            PersonSlot = targetMember.PersonSlot
        };

        return Result<GroupMemberDto>.Success(memberDto);
    }

    public async Task<Result<PaginatedResponseDto<ImportStatusDto>>> GetGroupImportsAsync(
        string groupId,
        Guid currentUserId,
        int page = 1,
        int limit = 20)
    {
        if (!Guid.TryParse(groupId, out var groupGuid))
            return Result<PaginatedResponseDto<ImportStatusDto>>.BadRequest(loc["InvalidGroupIdFormat"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);

        if (user == null)
            return Result<PaginatedResponseDto<ImportStatusDto>>.Unauthorized(loc["UserNotFound"]);

        var group = await unitOfWork.Groups
            .FirstOrDefaultAsync(g => g.Guid == groupGuid && g.DeletedAt == null);

        if (group == null)
            return Result<PaginatedResponseDto<ImportStatusDto>>.NotFound(loc["GroupNotFound"]);

        // Check if user is member of the group
        var isMember = await unitOfWork.GroupMembers
            .AnyAsync(gm => gm.GroupId == group.Id && gm.UserId == user.Id && gm.DeletedAt == null);

        if (!isMember)
            return Result<PaginatedResponseDto<ImportStatusDto>>.Forbidden(loc["AccessNotAllowed"]);

        // Get total count
        var totalCount = await unitOfWork.Imports
            .CountAsync(i => i.GroupId == group.Id);

        // Get paginated imports
        var imports = await unitOfWork.Imports
            .Where(i => i.GroupId == group.Id)
            .Include(i => i.Group)
            .Include(i => i.User)
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToListAsync();

        var importDtos = imports.Select(import => new ImportStatusDto(import)).ToList();

        var pagination = new PaginationDto
        {
            Page = page,
            Limit = limit,
            Total = totalCount,
            TotalPages = (int)Math.Ceiling((double)totalCount / limit),
            HasNext = page * limit < totalCount,
            HasPrev = page > 1
        };

        var paginatedResponse = PaginatedResponseDto<ImportStatusDto>.SuccessResponse(importDtos, pagination);
        return Result<PaginatedResponseDto<ImportStatusDto>>.Success(paginatedResponse);
    }

    public async Task<Result<ImportStatusDto>> GetImportStatusAsync(Guid importId, Guid currentUserId)
    {
        var import = await unitOfWork.Imports
            .Include(i => i.Group)
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.Guid == importId);
        if (import == null)
            return Result<ImportStatusDto>.NotFound(loc["ImportNotFound"]);

        var user = await unitOfWork.Users
            .FirstOrDefaultAsync(u => u.Guid == currentUserId && u.DeletedAt == null);
        if (user == null)
            return Result<ImportStatusDto>.Unauthorized(loc["UserNotFound"]);

        var isMember = await unitOfWork.GroupMembers
            .AnyAsync(gm => gm.GroupId == import.GroupId && gm.UserId == user.Id && gm.DeletedAt == null);
        if (!isMember)
            return Result<ImportStatusDto>.Forbidden(loc["AccessNotAllowed"]);

        var isImportOwner = import.UserId == user.Id;
        if (!isImportOwner)
            return Result<ImportStatusDto>.Forbidden(loc["OnlyOwnImports"]);

        var result = new ImportStatusDto(import);
        return Result<ImportStatusDto>.Success(result);
    }
}