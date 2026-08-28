using Microsoft.EntityFrameworkCore;
using SHMS.Web.Data;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Services;

/// <summary>
/// Group formation: creating a team, inviting peers by Student ID, and handling responses.
/// </summary>
public interface IGroupService
{
    Task<OperationResult> CreateGroupAsync(
        string leaderId, string name, int targetSize, string? note, CancellationToken ct = default);

    Task<OperationResult> InviteAsync(
        int groupId, string leaderId, string inviteeStudentNumber, CancellationToken ct = default);

    Task<OperationResult> RespondAsync(
        int groupMemberId, string studentId, bool accept, CancellationToken ct = default);

    Task<OperationResult> RemoveMemberAsync(
        int groupMemberId, string leaderId, CancellationToken ct = default);

    Task<OperationResult> LeaveGroupAsync(
        int groupId, string studentId, CancellationToken ct = default);

    Task<OperationResult> DisbandAsync(int groupId, string leaderId, CancellationToken ct = default);
}

/// <inheritdoc />
public class GroupService : IGroupService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<GroupService> _logger;

    public GroupService(ApplicationDbContext db, ILogger<GroupService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OperationResult> CreateGroupAsync(
        string leaderId, string name, int targetSize, string? note, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Fail("Give the group a name.");
        }

        if (targetSize is < 2 or > 20)
        {
            return OperationResult.Fail("A group must target between 2 and 20 beds.");
        }

        var leader = await _db.Users.FirstOrDefaultAsync(u => u.Id == leaderId, ct);
        if (leader is null)
        {
            return OperationResult.Fail("Your account could not be found.");
        }

        if (!leader.HasApplicationReadyProfile())
        {
            return OperationResult.Fail("Complete your own profile before forming a group.");
        }

        // One live group per student keeps the invitation model unambiguous — a student cannot be
        // simultaneously committed to two competing teams.
        var hasLiveGroup = await _db.GroupMembers
            .AnyAsync(m => m.StudentId == leaderId
                        && m.Status == GroupMemberStatus.Accepted
                        && m.Group!.Status != GroupStatus.Disbanded, ct);

        if (hasLiveGroup)
        {
            return OperationResult.Fail(
                "You are already in an active group. Leave or disband it before creating another.");
        }

        var group = new StudentGroup
        {
            Name = name.Trim(),
            LeaderId = leaderId,
            TargetSize = targetSize,
            Note = note,
            Status = GroupStatus.Forming,
            CreatedAt = DateTime.UtcNow
        };

        // The leader is a member too, pre-accepted.
        group.Members.Add(new GroupMember
        {
            StudentId = leaderId,
            Status = GroupMemberStatus.Accepted,
            IsLeader = true,
            InvitedAt = DateTime.UtcNow,
            RespondedAt = DateTime.UtcNow
        });

        _db.StudentGroups.Add(group);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Group {GroupId} created by {LeaderId}.", group.Id, leaderId);

        return OperationResult.Ok($"Group \"{group.Name}\" created. Now invite your roommates.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> InviteAsync(
        int groupId, string leaderId, string inviteeStudentNumber, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(inviteeStudentNumber))
        {
            return OperationResult.Fail("Enter the student ID of the person you want to invite.");
        }

        var group = await _db.StudentGroups
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct);

        if (group is null)
        {
            return OperationResult.Fail("Group not found.");
        }

        if (group.LeaderId != leaderId)
        {
            return OperationResult.Fail("Only the group leader can send invitations.");
        }

        if (group.Status is GroupStatus.Disbanded or GroupStatus.Allocated)
        {
            return OperationResult.Fail("This group is closed.");
        }

        if (group.Status == GroupStatus.Applied)
        {
            return OperationResult.Fail(
                "The group has a pending application. Withdraw it before changing the roster.");
        }

        var target = inviteeStudentNumber.Trim();

        var invitee = await _db.Users
            .FirstOrDefaultAsync(u => u.StudentId != null && u.StudentId == target, ct);

        if (invitee is null)
        {
            return OperationResult.Fail($"No student found with ID \"{target}\".");
        }

        if (invitee.Id == leaderId)
        {
            return OperationResult.Fail("You are already in your own group.");
        }

        if (!invitee.IsActive)
        {
            return OperationResult.Fail($"{invitee.FullName}'s account is deactivated.");
        }

        if (!invitee.HasApplicationReadyProfile())
        {
            return OperationResult.Fail(
                $"{invitee.FullName} has not finished their profile yet, so they cannot be added.");
        }

        var existing = group.Members.FirstOrDefault(m => m.StudentId == invitee.Id);
        if (existing is not null)
        {
            // Re-inviting someone who declined or was removed is reasonable; reuse the row so the
            // unique (group, student) index is respected.
            if (existing.Status is GroupMemberStatus.Invited)
            {
                return OperationResult.Fail($"{invitee.FullName} has already been invited.");
            }

            if (existing.Status is GroupMemberStatus.Accepted)
            {
                return OperationResult.Fail($"{invitee.FullName} is already in the group.");
            }

            existing.Status = GroupMemberStatus.Invited;
            existing.InvitedAt = DateTime.UtcNow;
            existing.RespondedAt = null;

            await _db.SaveChangesAsync(ct);
            return OperationResult.Ok($"{invitee.FullName} was invited again.");
        }

        // Count accepted + outstanding so the roster cannot overshoot the target size.
        var committed = group.Members.Count(m =>
            m.Status is GroupMemberStatus.Accepted or GroupMemberStatus.Invited);

        if (committed >= group.TargetSize)
        {
            return OperationResult.Fail(
                $"The group targets {group.TargetSize} beds and already has {committed} member(s) or pending invite(s).");
        }

        if (await IsStudentHousedAsync(invitee.Id, ct))
        {
            return OperationResult.Fail($"{invitee.FullName} already holds a room.");
        }

        var inOtherGroup = await _db.GroupMembers
            .AnyAsync(m => m.StudentId == invitee.Id
                        && m.StudentGroupId != groupId
                        && m.Status == GroupMemberStatus.Accepted
                        && m.Group!.Status != GroupStatus.Disbanded, ct);

        if (inOtherGroup)
        {
            return OperationResult.Fail($"{invitee.FullName} is already committed to another group.");
        }

        _db.GroupMembers.Add(new GroupMember
        {
            StudentGroupId = groupId,
            StudentId = invitee.Id,
            Status = GroupMemberStatus.Invited,
            IsLeader = false,
            InvitedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("{LeaderId} invited {InviteeId} to group {GroupId}.", leaderId, invitee.Id, groupId);

        return OperationResult.Ok($"Invitation sent to {invitee.FullName}.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> RespondAsync(
        int groupMemberId, string studentId, bool accept, CancellationToken ct = default)
    {
        var member = await _db.GroupMembers
            .Include(m => m.Group)
                .ThenInclude(g => g!.Members)
            .FirstOrDefaultAsync(m => m.Id == groupMemberId, ct);

        if (member is null)
        {
            return OperationResult.Fail("Invitation not found.");
        }

        if (member.StudentId != studentId)
        {
            return OperationResult.Fail("That invitation is not addressed to you.");
        }

        if (member.Status != GroupMemberStatus.Invited)
        {
            return OperationResult.Fail("You have already responded to this invitation.");
        }

        var group = member.Group;
        if (group is null || group.Status is GroupStatus.Disbanded)
        {
            return OperationResult.Fail("That group no longer exists.");
        }

        if (accept)
        {
            if (await IsStudentHousedAsync(studentId, ct))
            {
                return OperationResult.Fail("You already hold a room, so you cannot join a group.");
            }

            var inOtherGroup = await _db.GroupMembers
                .AnyAsync(m => m.StudentId == studentId
                            && m.StudentGroupId != group.Id
                            && m.Status == GroupMemberStatus.Accepted
                            && m.Group!.Status != GroupStatus.Disbanded, ct);

            if (inOtherGroup)
            {
                return OperationResult.Fail(
                    "You are already committed to another group. Leave it first.");
            }
        }

        member.Respond(accept);

        // Promote the group to Ready once every invitation is answered and the team is viable.
        if (group.Status == GroupStatus.Forming
            && group.Members.Count(m => m.Status == GroupMemberStatus.Invited) == 0
            && group.Members.Count(m => m.Status == GroupMemberStatus.Accepted) >= 2)
        {
            group.Status = GroupStatus.Ready;
        }

        await _db.SaveChangesAsync(ct);

        return OperationResult.Ok(accept
            ? $"You joined \"{group.Name}\"."
            : $"You declined the invitation to \"{group.Name}\".");
    }

    /// <inheritdoc />
    public async Task<OperationResult> RemoveMemberAsync(
        int groupMemberId, string leaderId, CancellationToken ct = default)
    {
        var member = await _db.GroupMembers
            .Include(m => m.Group)
            .Include(m => m.Student)
            .FirstOrDefaultAsync(m => m.Id == groupMemberId, ct);

        if (member is null)
        {
            return OperationResult.Fail("Member not found.");
        }

        var group = member.Group;
        if (group is null)
        {
            return OperationResult.Fail("Group not found.");
        }

        if (group.LeaderId != leaderId)
        {
            return OperationResult.Fail("Only the group leader can remove members.");
        }

        if (member.IsLeader)
        {
            return OperationResult.Fail("The leader cannot be removed. Disband the group instead.");
        }

        if (group.Status == GroupStatus.Applied)
        {
            return OperationResult.Fail(
                "The group has a pending application. Withdraw it before changing the roster.");
        }

        if (group.Status is GroupStatus.Allocated or GroupStatus.Disbanded)
        {
            return OperationResult.Fail("This group is closed.");
        }

        member.Status = GroupMemberStatus.Removed;
        member.RespondedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return OperationResult.Ok($"{member.Student?.FullName ?? "Member"} removed from the group.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> LeaveGroupAsync(
        int groupId, string studentId, CancellationToken ct = default)
    {
        var member = await _db.GroupMembers
            .Include(m => m.Group)
            .FirstOrDefaultAsync(m => m.StudentGroupId == groupId && m.StudentId == studentId, ct);

        if (member is null)
        {
            return OperationResult.Fail("You are not a member of that group.");
        }

        if (member.IsLeader)
        {
            return OperationResult.Fail("As leader you must disband the group instead of leaving.");
        }

        if (member.Group?.Status == GroupStatus.Applied)
        {
            return OperationResult.Fail(
                "The group has a pending application. Ask the leader to withdraw it first.");
        }

        if (member.Group?.Status == GroupStatus.Allocated)
        {
            return OperationResult.Fail("This group has already been allocated a room.");
        }

        member.Status = GroupMemberStatus.Left;
        member.RespondedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return OperationResult.Ok("You left the group.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> DisbandAsync(
        int groupId, string leaderId, CancellationToken ct = default)
    {
        var group = await _db.StudentGroups
            .Include(g => g.AllocationRequests)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct);

        if (group is null)
        {
            return OperationResult.Fail("Group not found.");
        }

        if (group.LeaderId != leaderId)
        {
            return OperationResult.Fail("Only the group leader can disband the group.");
        }

        if (group.Status == GroupStatus.Allocated)
        {
            return OperationResult.Fail("An allocated group cannot be disbanded.");
        }

        // Withdraw any outstanding bid so it stops occupying a slot in the public rank list.
        foreach (var request in group.AllocationRequests.Where(r => r.Status == RequestStatus.Pending))
        {
            request.Status = RequestStatus.Cancelled;
            request.DecisionAt = DateTime.UtcNow;
            request.DecisionNote = "The group was disbanded.";
        }

        group.Status = GroupStatus.Disbanded;
        group.DisbandedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Group {GroupId} disbanded by {LeaderId}.", groupId, leaderId);

        return OperationResult.Ok($"Group \"{group.Name}\" disbanded.");
    }

    private Task<bool> IsStudentHousedAsync(string studentId, CancellationToken ct) =>
        _db.RoomAllocations.AnyAsync(a => a.StudentId == studentId && a.IsActive, ct);
}
