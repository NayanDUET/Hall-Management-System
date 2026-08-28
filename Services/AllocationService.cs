using Microsoft.EntityFrameworkCore;
using SHMS.Web.Data;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Services;

/// <summary>
/// Application and approval workflow for room allocation.
/// </summary>
public interface IAllocationService
{
    Task<SubmissionResult> SubmitIndividualRequestAsync(
        string studentId, int roomId, string? note, CancellationToken ct = default);

    Task<SubmissionResult> SubmitGroupRequestAsync(
        string leaderId, int groupId, int roomId, string? note, CancellationToken ct = default);

    Task<OperationResult> ApproveAsync(
        int requestId, string adminId, string? decisionNote, CancellationToken ct = default);

    Task<OperationResult> RejectAsync(
        int requestId, string adminId, string? decisionNote, CancellationToken ct = default);

    Task<OperationResult> CancelAsync(int requestId, string userId, CancellationToken ct = default);

    Task<OperationResult> VacateAsync(
        int allocationId, string adminId, string? reason, CancellationToken ct = default);

    Task<OperationResult> ManualAssignAsync(
        int roomId, string studentId, string adminId, CancellationToken ct = default);
}

/// <inheritdoc />
public class AllocationService : IAllocationService
{
    private readonly ApplicationDbContext _db;
    private readonly IPriorityService _priority;
    private readonly ILogger<AllocationService> _logger;

    public AllocationService(
        ApplicationDbContext db,
        IPriorityService priority,
        ILogger<AllocationService> logger)
    {
        _db = db;
        _priority = priority;
        _logger = logger;
    }

    // ==================================================================
    // Submission
    // ==================================================================

    /// <inheritdoc />
    public async Task<SubmissionResult> SubmitIndividualRequestAsync(
        string studentId, int roomId, string? note, CancellationToken ct = default)
    {
        var student = await _db.Users.FirstOrDefaultAsync(u => u.Id == studentId, ct);
        if (student is null)
        {
            return SubmissionResult.Fail("Your account could not be found.");
        }

        if (!student.IsActive)
        {
            return SubmissionResult.Fail("Your account is deactivated. Contact the hall office.");
        }

        if (!student.HasApplicationReadyProfile())
        {
            return SubmissionResult.Fail(
                "Complete your profile — full name, student ID, department, semester and CGPA — before applying.");
        }

        var room = await LoadRoomWithOccupancyAsync(roomId, ct);
        if (room is null)
        {
            return SubmissionResult.Fail("That room does not exist.");
        }

        if (!room.IsActive)
        {
            return SubmissionResult.Fail("That room is not currently open for allocation.");
        }

        if (room.AvailableBeds < 1)
        {
            return SubmissionResult.Fail($"Room {room.RoomNumber} is already full.");
        }

        if (await IsStudentHousedAsync(studentId, ct))
        {
            return SubmissionResult.Fail(
                "You already hold a room. Ask the provost to release it before applying elsewhere.");
        }

        if (await HasPendingRequestForRoomAsync(studentId, roomId, ct))
        {
            return SubmissionResult.Fail("You already have a pending request for this room.");
        }

        var request = new AllocationRequest
        {
            RoomId = roomId,
            RequestType = RequestType.Individual,
            StudentGroupId = null,
            RequestedById = studentId,
            BedsRequested = 1,
            PriorityScore = _priority.ComputeIndividualScore(student),
            Status = RequestStatus.Pending,
            ApplicantNote = note,
            SubmittedAt = DateTime.UtcNow
        };

        request.Members.Add(new AllocationRequestMember
        {
            StudentId = studentId,
            CgpaSnapshot = student.CGPA ?? 0m,
            DepartmentSnapshot = student.Department,
            SemesterSnapshot = student.Semester,
            IsLeader = true
        });

        _db.AllocationRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Individual request {RequestId} submitted by {StudentId} for room {RoomId} at score {Score}.",
            request.Id, studentId, roomId, request.PriorityScore);

        return SubmissionResult.Ok(
            request.Id,
            $"Application submitted for room {room.RoomNumber}. You now appear on its public rank list.");
    }

    /// <inheritdoc />
    public async Task<SubmissionResult> SubmitGroupRequestAsync(
        string leaderId, int groupId, int roomId, string? note, CancellationToken ct = default)
    {
        var group = await _db.StudentGroups
            .Include(g => g.Members)
                .ThenInclude(m => m.Student)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct);

        if (group is null)
        {
            return SubmissionResult.Fail("That group does not exist.");
        }

        if (group.LeaderId != leaderId)
        {
            return SubmissionResult.Fail("Only the group leader can submit an application.");
        }

        if (group.Status == GroupStatus.Disbanded)
        {
            return SubmissionResult.Fail("This group has been disbanded.");
        }

        if (group.Status == GroupStatus.Allocated)
        {
            return SubmissionResult.Fail("This group has already been allocated a room.");
        }

        // One live bid per group. Without this a group could sit in several room queues at once,
        // and cancelling or rejecting one of them would reset the group's status while the others
        // were still pending — leaving the group's state disagreeing with its own applications.
        if (group.Status == GroupStatus.Applied)
        {
            return SubmissionResult.Fail(
                "This group already has an application waiting for a decision. Withdraw it first "
                + "if you would rather apply for a different room.");
        }

        if (group.PendingInviteCount > 0)
        {
            return SubmissionResult.Fail(
                $"{group.PendingInviteCount} invitation(s) are still unanswered. Wait for everyone to respond.");
        }

        var accepted = group.AcceptedMembers.ToList();

        if (accepted.Count < 2)
        {
            return SubmissionResult.Fail(
                "A group needs at least two accepted members. Apply individually instead.");
        }

        var incomplete = accepted
            .Where(m => m.Student is null || !m.Student.HasApplicationReadyProfile())
            .Select(m => m.Student?.FullName ?? m.StudentId)
            .ToList();

        if (incomplete.Count > 0)
        {
            return SubmissionResult.Fail(
                "These members must complete their profile (CGPA included) first: "
                + string.Join(", ", incomplete));
        }

        var room = await LoadRoomWithOccupancyAsync(roomId, ct);
        if (room is null)
        {
            return SubmissionResult.Fail("That room does not exist.");
        }

        if (!room.IsActive)
        {
            return SubmissionResult.Fail("That room is not currently open for allocation.");
        }

        if (!room.SupportsGroupApplication)
        {
            return SubmissionResult.Fail(
                $"Room {room.RoomNumber} is a single and cannot take a group application.");
        }

        if (room.AvailableBeds < accepted.Count)
        {
            return SubmissionResult.Fail(
                $"Room {room.RoomNumber} has {room.AvailableBeds} free bed(s) but your group needs {accepted.Count}.");
        }

        var memberIds = accepted.Select(m => m.StudentId).ToList();

        var housed = await _db.RoomAllocations
            .Where(a => a.IsActive && memberIds.Contains(a.StudentId))
            .Select(a => a.Student!.FullName)
            .ToListAsync(ct);

        if (housed.Count > 0)
        {
            return SubmissionResult.Fail(
                "These members already hold a room: " + string.Join(", ", housed));
        }

        var duplicate = await _db.AllocationRequests
            .AnyAsync(r => r.RoomId == roomId
                        && r.Status == RequestStatus.Pending
                        && r.StudentGroupId == groupId, ct);

        if (duplicate)
        {
            return SubmissionResult.Fail("This group already has a pending request for this room.");
        }

        var now = DateTime.UtcNow;

        var request = new AllocationRequest
        {
            RoomId = roomId,
            RequestType = RequestType.Group,
            StudentGroupId = groupId,
            RequestedById = leaderId,
            BedsRequested = accepted.Count,
            PriorityScore = _priority.ComputeGroupScore(accepted.Select(m => m.Student!.CGPA ?? 0m)),
            Status = RequestStatus.Pending,
            ApplicantNote = note,
            SubmittedAt = now
        };

        foreach (var member in accepted)
        {
            request.Members.Add(new AllocationRequestMember
            {
                StudentId = member.StudentId,
                CgpaSnapshot = member.Student!.CGPA ?? 0m,
                DepartmentSnapshot = member.Student.Department,
                SemesterSnapshot = member.Student.Semester,
                IsLeader = member.StudentId == leaderId
            });
        }

        group.Status = GroupStatus.Applied;

        _db.AllocationRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Group request {RequestId} submitted by group {GroupId} for room {RoomId}: {Beds} beds at avg CGPA {Score}.",
            request.Id, groupId, roomId, request.BedsRequested, request.PriorityScore);

        return SubmissionResult.Ok(
            request.Id,
            $"Group application submitted for room {room.RoomNumber} with an average CGPA of {request.PriorityScore:0.00}.");
    }

    // ==================================================================
    // Provost decisions
    // ==================================================================

    /// <summary>
    /// Approves a request: assigns every member a bed, marks the request approved, and clears
    /// requests that the decision has just invalidated.
    ///
    /// <para>Two kinds of request get superseded. First, any other pending request involving one of
    /// the newly housed students — they have a room now, so their other bids are moot. Second, any
    /// pending request for this room that no longer fits in the beds that remain. Both run inside
    /// the same transaction as the allocation so the queue can never be left half-updated.</para>
    /// </summary>
    public async Task<OperationResult> ApproveAsync(
        int requestId, string adminId, string? decisionNote, CancellationToken ct = default)
    {
        var request = await _db.AllocationRequests
            .Include(r => r.Members)
                .ThenInclude(m => m.Student)
            .Include(r => r.Room)
                .ThenInclude(room => room!.Allocations)
            .Include(r => r.StudentGroup)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request is null)
        {
            return OperationResult.Fail("Request not found.");
        }

        if (request.Status != RequestStatus.Pending)
        {
            return OperationResult.Fail(
                $"This request is already {request.Status.ToString().ToLowerInvariant()}.");
        }

        var room = request.Room;
        if (room is null)
        {
            return OperationResult.Fail("The requested room no longer exists.");
        }

        if (!room.IsActive)
        {
            return OperationResult.Fail(
                $"Room {room.RoomNumber} is withdrawn from allocation. Reactivate it first.");
        }

        var availableBeds = room.Capacity - room.Allocations.Count(a => a.IsActive);
        if (availableBeds < request.BedsRequested)
        {
            return OperationResult.Fail(
                $"Room {room.RoomNumber} has only {availableBeds} free bed(s); this request needs {request.BedsRequested}.");
        }

        var memberIds = request.Members.Select(m => m.StudentId).ToList();
        if (memberIds.Count == 0)
        {
            return OperationResult.Fail("This request has no applicants attached — it cannot be approved.");
        }

        // Re-check housing at decision time: the provost may have approved another request
        // for one of these students moments ago.
        var alreadyHoused = await _db.RoomAllocations
            .Where(a => a.IsActive && memberIds.Contains(a.StudentId))
            .Select(a => a.Student!.FullName)
            .ToListAsync(ct);

        if (alreadyHoused.Count > 0)
        {
            return OperationResult.Fail(
                "Already allocated elsewhere: " + string.Join(", ", alreadyHoused)
                + ". Release those beds first or reject this request.");
        }

        var now = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        try
        {
            // 0. Re-count the beds inside the transaction. The count above was taken outside it, so
            //    a concurrent approval could have filled the room in between — without this the room
            //    could be pushed past its capacity.
            var bedsTakenNow = await _db.RoomAllocations
                .CountAsync(a => a.RoomId == room.Id && a.IsActive, ct);

            availableBeds = room.Capacity - bedsTakenNow;

            if (availableBeds < request.BedsRequested)
            {
                await tx.RollbackAsync(ct);
                return OperationResult.Fail(
                    $"Room {room.RoomNumber} filled up while this request was on screen; only "
                    + $"{availableBeds} bed(s) remain but this request needs {request.BedsRequested}.");
            }

            // 1. Hand out the beds.
            foreach (var member in request.Members)
            {
                _db.RoomAllocations.Add(new RoomAllocation
                {
                    RoomId = room.Id,
                    StudentId = member.StudentId,
                    AllocationRequestId = request.Id,
                    AllocatedOn = now,
                    IsActive = true
                });
            }

            // 2. Close out the request.
            request.Status = RequestStatus.Approved;
            request.DecisionAt = now;
            request.DecidedById = adminId;
            request.DecisionNote = decisionNote;

            if (request.StudentGroup is not null)
            {
                request.StudentGroup.Status = GroupStatus.Allocated;
            }

            // 3. Supersede other pending bids from the students we just housed.
            var conflicting = await _db.AllocationRequests
                .Include(r => r.StudentGroup)
                .Where(r => r.Id != request.Id
                         && r.Status == RequestStatus.Pending
                         && r.Members.Any(m => memberIds.Contains(m.StudentId)))
                .ToListAsync(ct);

            foreach (var other in conflicting)
            {
                Supersede(other, now, "An applicant on this request was allocated another room.");
            }

            // 4. Supersede pending bids for this room that no longer fit.
            var remainingBeds = availableBeds - request.BedsRequested;
            var supersededIds = conflicting.Select(c => c.Id).ToHashSet();

            var oversized = await _db.AllocationRequests
                .Include(r => r.StudentGroup)
                .Where(r => r.RoomId == room.Id
                         && r.Id != request.Id
                         && r.Status == RequestStatus.Pending
                         && r.BedsRequested > remainingBeds)
                .ToListAsync(ct);

            foreach (var other in oversized.Where(o => !supersededIds.Contains(o.Id)))
            {
                Supersede(
                    other,
                    now,
                    remainingBeds == 0
                        ? $"Room {room.RoomNumber} is now full."
                        : $"Only {remainingBeds} bed(s) remain in room {room.RoomNumber}.");
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation(
                "Request {RequestId} approved by {AdminId}: {Beds} bed(s) in room {RoomId}. "
                + "{ConflictCount} conflicting and {OversizedCount} oversized request(s) superseded.",
                request.Id, adminId, request.BedsRequested, room.Id,
                conflicting.Count, oversized.Count);

            var who = request.IsGroupRequest
                ? $"{request.BedsRequested} students"
                : request.Members.First().Student?.FullName ?? "the applicant";

            return OperationResult.Ok($"Approved — {who} allocated to room {room.RoomNumber}.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            _logger.LogError(ex, "Failed to approve allocation request {RequestId}.", requestId);
            return OperationResult.Fail("Could not complete the allocation. Nothing was changed.");
        }
    }

    /// <inheritdoc />
    public async Task<OperationResult> RejectAsync(
        int requestId, string adminId, string? decisionNote, CancellationToken ct = default)
    {
        var request = await _db.AllocationRequests
            .Include(r => r.StudentGroup)
            .Include(r => r.Room)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request is null)
        {
            return OperationResult.Fail("Request not found.");
        }

        if (request.Status != RequestStatus.Pending)
        {
            return OperationResult.Fail(
                $"This request is already {request.Status.ToString().ToLowerInvariant()}.");
        }

        request.Status = RequestStatus.Rejected;
        request.DecisionAt = DateTime.UtcNow;
        request.DecidedById = adminId;
        request.DecisionNote = decisionNote;

        // The group is free to bid again elsewhere.
        if (request.StudentGroup is not null && request.StudentGroup.Status == GroupStatus.Applied)
        {
            request.StudentGroup.Status = GroupStatus.Ready;
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Request {RequestId} rejected by {AdminId}.", requestId, adminId);

        return OperationResult.Ok(
            $"Request for room {request.Room?.RoomNumber ?? "—"} rejected.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> CancelAsync(
        int requestId, string userId, CancellationToken ct = default)
    {
        var request = await _db.AllocationRequests
            .Include(r => r.StudentGroup)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request is null)
        {
            return OperationResult.Fail("Request not found.");
        }

        if (request.RequestedById != userId)
        {
            return OperationResult.Fail("You can only withdraw a request you submitted.");
        }

        if (!request.CanBeCancelled)
        {
            return OperationResult.Fail("Only a pending request can be withdrawn.");
        }

        request.Status = RequestStatus.Cancelled;
        request.DecisionAt = DateTime.UtcNow;
        request.DecisionNote = "Withdrawn by the applicant.";

        if (request.StudentGroup is not null && request.StudentGroup.Status == GroupStatus.Applied)
        {
            request.StudentGroup.Status = GroupStatus.Ready;
        }

        await _db.SaveChangesAsync(ct);

        return OperationResult.Ok("Request withdrawn.");
    }

    // ==================================================================
    // Manual overrides
    // ==================================================================

    /// <inheritdoc />
    public async Task<OperationResult> VacateAsync(
        int allocationId, string adminId, string? reason, CancellationToken ct = default)
    {
        var allocation = await _db.RoomAllocations
            .Include(a => a.Student)
            .Include(a => a.Room)
            .FirstOrDefaultAsync(a => a.Id == allocationId, ct);

        if (allocation is null)
        {
            return OperationResult.Fail("Allocation not found.");
        }

        if (!allocation.IsActive)
        {
            return OperationResult.Fail("That bed has already been released.");
        }

        allocation.Vacate(reason);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Allocation {AllocationId} vacated by {AdminId}.", allocationId, adminId);

        return OperationResult.Ok(
            $"{allocation.Student?.FullName ?? "Student"} released from room {allocation.Room?.RoomNumber ?? "—"}.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> ManualAssignAsync(
        int roomId, string studentId, string adminId, CancellationToken ct = default)
    {
        var room = await LoadRoomWithOccupancyAsync(roomId, ct);
        if (room is null)
        {
            return OperationResult.Fail("Room not found.");
        }

        if (room.AvailableBeds < 1)
        {
            return OperationResult.Fail($"Room {room.RoomNumber} is full.");
        }

        var student = await _db.Users.FirstOrDefaultAsync(u => u.Id == studentId, ct);
        if (student is null)
        {
            return OperationResult.Fail("Student not found.");
        }

        if (await IsStudentHousedAsync(studentId, ct))
        {
            return OperationResult.Fail($"{student.FullName} already holds a room.");
        }

        var now = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        try
        {
            _db.RoomAllocations.Add(new RoomAllocation
            {
                RoomId = roomId,
                StudentId = studentId,
                AllocationRequestId = null,
                AllocatedOn = now,
                IsActive = true,
                Remarks = "Assigned directly by the hall office."
            });

            // Their outstanding bids are now moot.
            var pending = await _db.AllocationRequests
                .Include(r => r.StudentGroup)
                .Where(r => r.Status == RequestStatus.Pending
                         && r.Members.Any(m => m.StudentId == studentId))
                .ToListAsync(ct);

            foreach (var other in pending)
            {
                Supersede(other, now, "The applicant was assigned a room directly by the hall office.");
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation(
                "{AdminId} manually assigned {StudentId} to room {RoomId}.", adminId, studentId, roomId);

            return OperationResult.Ok($"{student.FullName} assigned to room {room.RoomNumber}.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            _logger.LogError(ex, "Manual assignment of {StudentId} to room {RoomId} failed.", studentId, roomId);
            return OperationResult.Fail("Could not assign the student. Nothing was changed.");
        }
    }

    // ==================================================================
    // Helpers
    // ==================================================================

    /// <summary>Marks a request superseded and frees its group to bid again.</summary>
    private static void Supersede(AllocationRequest request, DateTime when, string reason)
    {
        request.Status = RequestStatus.Superseded;
        request.DecisionAt = when;
        request.DecisionNote = reason;

        if (request.StudentGroup is not null && request.StudentGroup.Status == GroupStatus.Applied)
        {
            request.StudentGroup.Status = GroupStatus.Ready;
        }
    }

    /// <summary>Loads a room with the allocations needed by the computed occupancy properties.</summary>
    private Task<Room?> LoadRoomWithOccupancyAsync(int roomId, CancellationToken ct) =>
        _db.Rooms
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
            .FirstOrDefaultAsync(r => r.Id == roomId, ct);

    private Task<bool> IsStudentHousedAsync(string studentId, CancellationToken ct) =>
        _db.RoomAllocations.AnyAsync(a => a.StudentId == studentId && a.IsActive, ct);

    private Task<bool> HasPendingRequestForRoomAsync(string studentId, int roomId, CancellationToken ct) =>
        _db.AllocationRequests.AnyAsync(
            r => r.RoomId == roomId
              && r.Status == RequestStatus.Pending
              && r.Members.Any(m => m.StudentId == studentId), ct);
}
