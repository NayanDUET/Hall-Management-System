using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// A bid for beds in a specific room, submitted either by one student or by a group.
///
/// <para><b>Why the score is stored rather than computed on read:</b> the SRS makes the ranked queue
/// public and binding. If a student edited their CGPA after applying, a live-computed score would
/// silently reshuffle the queue. Freezing <see cref="PriorityScore"/> and
/// <see cref="AllocationRequestMember.CgpaSnapshot"/> at submission time makes the ranking
/// auditable and tamper-resistant.</para>
/// </summary>
public class AllocationRequest
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Room")]
    public int RoomId { get; set; }

    [Display(Name = "Type")]
    public RequestType RequestType { get; set; } = RequestType.Individual;

    /// <summary>Set only for <see cref="RequestType.Group"/> requests.</summary>
    [Display(Name = "Group")]
    public int? StudentGroupId { get; set; }

    /// <summary>
    /// The user who pressed Apply — the applicant for individual requests, the leader for groups.
    /// </summary>
    [Required]
    [Display(Name = "Submitted By")]
    public string RequestedById { get; set; } = string.Empty;

    /// <summary>
    /// How many beds this request would consume: 1 for an individual, the accepted-member count
    /// for a group. This is the primary sort key for the queue.
    /// </summary>
    [Range(1, 20)]
    [Display(Name = "Beds Requested")]
    public int BedsRequested { get; set; } = 1;

    /// <summary>
    /// Frozen merit score: the applicant's CGPA, or the group's average CGPA. Secondary sort key.
    /// </summary>
    [Range(0.00, 4.00)]
    [Display(Name = "Priority Score")]
    public decimal PriorityScore { get; set; }

    [Display(Name = "Status")]
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    [StringLength(500)]
    [Display(Name = "Message to Provost")]
    public string? ApplicantNote { get; set; }

    [Display(Name = "Submitted At")]
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Decided At")]
    public DateTime? DecisionAt { get; set; }

    /// <summary>The provost/admin who accepted or rejected. Null for pending or auto-superseded rows.</summary>
    [Display(Name = "Decided By")]
    public string? DecidedById { get; set; }

    [StringLength(500)]
    [Display(Name = "Decision Note")]
    public string? DecisionNote { get; set; }

    // ---------------- Navigation ----------------

    public Room? Room { get; set; }

    public StudentGroup? StudentGroup { get; set; }

    public ApplicationUser? RequestedBy { get; set; }

    public ApplicationUser? DecidedBy { get; set; }

    /// <summary>
    /// Frozen roster: one row per student covered by this request, with the CGPA used in scoring.
    /// Individual requests have exactly one member row.
    /// </summary>
    public ICollection<AllocationRequestMember> Members { get; set; } = new List<AllocationRequestMember>();

    /// <summary>Allocations created when this request was approved.</summary>
    public ICollection<RoomAllocation> ResultingAllocations { get; set; } = new List<RoomAllocation>();

    // ---------------- Computed (not mapped) ----------------

    [NotMapped]
    public bool IsPending => Status == RequestStatus.Pending;

    /// <summary>A pending request can still be withdrawn by its owner.</summary>
    [NotMapped]
    public bool CanBeCancelled => Status == RequestStatus.Pending;

    [NotMapped]
    public bool IsGroupRequest => RequestType == RequestType.Group;

    [NotMapped]
    public string StatusBadgeClass => Status switch
    {
        RequestStatus.Pending => "bg-warning text-dark",
        RequestStatus.Approved => "bg-success",
        RequestStatus.Rejected => "bg-danger",
        RequestStatus.Cancelled => "bg-secondary",
        RequestStatus.Superseded => "bg-dark",
        _ => "bg-secondary"
    };

    [NotMapped]
    public string TypeBadgeClass => IsGroupRequest ? "bg-primary" : "bg-info text-dark";

    /// <summary>"Group of 4" / "Individual" for table cells.</summary>
    [NotMapped]
    public string TypeLabel => IsGroupRequest ? $"Group of {BedsRequested}" : "Individual";

    /// <summary>Comma-separated member names, for compact display in the admin feed.</summary>
    [NotMapped]
    public string MemberSummary =>
        Members.Count == 0
            ? "—"
            : string.Join(", ", Members
                .OrderByDescending(m => m.CgpaSnapshot)
                .Select(m => m.Student?.FullName ?? m.StudentId));
}
