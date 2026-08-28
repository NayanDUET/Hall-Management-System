using Microsoft.EntityFrameworkCore;
using SHMS.Web.Data;
using SHMS.Web.Models.Enums;
using SHMS.Web.ViewModels;

namespace SHMS.Web.Services;

/// <summary>
/// Read-side queries shared by the public room directory and the provost's screens.
/// Centralised so the rank list a student sees is built by the same code path the provost sees.
/// </summary>
public interface IRoomQueryService
{
    /// <summary>
    /// Builds a room's public rank list: every pending request in queue order, with the frozen
    /// member CGPAs so anyone can verify a group's average.
    /// </summary>
    Task<List<RankedApplicantViewModel>> GetRankedApplicantsAsync(
        int roomId, string? viewerId, CancellationToken ct = default);

    /// <summary>Pending request count per room id, for directory and management tables.</summary>
    Task<Dictionary<int, int>> GetPendingCountsAsync(CancellationToken ct = default);

    /// <summary>Free beds per room id, computed from active allocations.</summary>
    Task<Dictionary<int, int>> GetAvailableBedsAsync(CancellationToken ct = default);
}

/// <inheritdoc />
public class RoomQueryService : IRoomQueryService
{
    private readonly ApplicationDbContext _db;
    private readonly IPriorityService _priority;

    public RoomQueryService(ApplicationDbContext db, IPriorityService priority)
    {
        _db = db;
        _priority = priority;
    }

    /// <inheritdoc />
    public async Task<List<RankedApplicantViewModel>> GetRankedApplicantsAsync(
        int roomId, string? viewerId, CancellationToken ct = default)
    {
        var pending = await _priority
            .RankQuery(_db.AllocationRequests
                .AsNoTracking()
                .Include(r => r.Members)
                    .ThenInclude(m => m.Student)
                .Where(r => r.RoomId == roomId && r.Status == RequestStatus.Pending))
            .ToListAsync(ct);

        var ranked = new List<RankedApplicantViewModel>(pending.Count);
        var position = 1;

        foreach (var request in pending)
        {
            var members = request.Members
                .OrderByDescending(m => m.IsLeader)
                .ThenByDescending(m => m.CgpaSnapshot)
                .Select(m => new RankedMemberViewModel
                {
                    Name = m.Student?.FullName ?? "Unknown",
                    StudentNumber = m.Student?.StudentId,
                    Department = m.DepartmentSnapshot ?? m.Student?.Department,
                    Cgpa = m.CgpaSnapshot,
                    IsLeader = m.IsLeader
                })
                .ToList();

            ranked.Add(new RankedApplicantViewModel
            {
                Position = position++,
                RequestId = request.Id,
                RequestType = request.RequestType,
                BedsRequested = request.BedsRequested,
                PriorityScore = request.PriorityScore,
                SubmittedAt = request.SubmittedAt,
                ApplicantNames = members.Count == 0
                    ? "—"
                    : string.Join(", ", members.Select(m => m.Name)),
                Members = members,
                IsViewer = viewerId is not null
                           && request.Members.Any(m => m.StudentId == viewerId)
            });
        }

        return ranked;
    }

    /// <inheritdoc />
    public Task<Dictionary<int, int>> GetPendingCountsAsync(CancellationToken ct = default) =>
        _db.AllocationRequests
            .AsNoTracking()
            .Where(r => r.Status == RequestStatus.Pending)
            .GroupBy(r => r.RoomId)
            .Select(g => new { RoomId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoomId, x => x.Count, ct);

    /// <inheritdoc />
    public async Task<Dictionary<int, int>> GetAvailableBedsAsync(CancellationToken ct = default)
    {
        var rows = await _db.Rooms
            .AsNoTracking()
            .Select(r => new
            {
                r.Id,
                r.Capacity,
                Occupied = r.Allocations.Count(a => a.IsActive)
            })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.Id, r => Math.Max(0, r.Capacity - r.Occupied));
    }
}
