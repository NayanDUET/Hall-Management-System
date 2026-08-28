using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.ViewModels;

/// <summary>
/// The public room directory. Anonymous visitors see the whole thing — transparency is the
/// point of the system.
/// </summary>
public class RoomDirectoryViewModel
{
    public Hall? Hall { get; set; }

    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();

    /// <summary>Pending request counts per room id, for the "N applicants" column.</summary>
    public IReadOnlyDictionary<int, int> PendingCounts { get; set; } = new Dictionary<int, int>();

    /// <summary>Plain-English statement of the ranking rule, shown above the table.</summary>
    public string RuleDescription { get; set; } = string.Empty;

    // ---------------- Filters ----------------

    [Display(Name = "Floor")]
    public int? FloorFilter { get; set; }

    [Display(Name = "Room Type")]
    public RoomType? TypeFilter { get; set; }

    [Display(Name = "Availability")]
    public string? AvailabilityFilter { get; set; }

    [Display(Name = "Search")]
    public string? Search { get; set; }

    public IReadOnlyList<int> AvailableFloors { get; set; } = Array.Empty<int>();

    // ---------------- Summary tiles ----------------

    public int TotalRooms => Rooms.Count;

    public int TotalBeds => Rooms.Where(r => r.IsActive).Sum(r => r.Capacity);

    public int OccupiedBeds => Rooms.Where(r => r.IsActive).Sum(r => r.OccupiedBeds);

    public int FreeBeds => Math.Max(0, TotalBeds - OccupiedBeds);

    public int OccupancyPercent => TotalBeds == 0 ? 0 : (int)Math.Round(OccupiedBeds * 100.0 / TotalBeds);

    /// <summary>Whether the signed-in student can still apply (not already housed).</summary>
    public bool ViewerCanApply { get; set; }

    /// <summary>Room ids the viewer already has a pending request for.</summary>
    public IReadOnlyCollection<int> ViewerPendingRoomIds { get; set; } = Array.Empty<int>();
}

/// <summary>
/// One member inside a ranked request, with the CGPA that was frozen at submission time.
/// </summary>
public class RankedMemberViewModel
{
    public string Name { get; set; } = string.Empty;

    public string? StudentNumber { get; set; }

    public string? Department { get; set; }

    public decimal Cgpa { get; set; }

    public bool IsLeader { get; set; }
}

/// <summary>
/// One row of a room's public rank list. Position is 1-based and reflects the live ordering.
/// </summary>
public class RankedApplicantViewModel
{
    public int Position { get; set; }

    public int RequestId { get; set; }

    public RequestType RequestType { get; set; }

    public string ApplicantNames { get; set; } = string.Empty;

    public int BedsRequested { get; set; }

    public decimal PriorityScore { get; set; }

    public DateTime SubmittedAt { get; set; }

    /// <summary>True when this row belongs to the signed-in viewer, so it can be highlighted.</summary>
    public bool IsViewer { get; set; }

    /// <summary>Per-member CGPAs, so a group's average can be checked by anyone.</summary>
    public IReadOnlyList<RankedMemberViewModel> Members { get; set; }
        = Array.Empty<RankedMemberViewModel>();

    public bool IsGroup => RequestType == RequestType.Group;

    public string TypeLabel => IsGroup ? $"Group of {BedsRequested}" : "Individual";

    public string TypeBadgeClass => IsGroup ? "bg-primary" : "bg-info text-dark";

    /// <summary>Gold/silver/bronze styling for the top three positions.</summary>
    public string PositionBadgeClass => Position switch
    {
        1 => "bg-success",
        2 => "bg-primary",
        3 => "bg-info text-dark",
        _ => "bg-secondary"
    };
}

/// <summary>Room detail page: residents, the public rank list, and the viewer's options.</summary>
public class RoomDetailsViewModel
{
    public Room Room { get; set; } = null!;

    public IReadOnlyList<RoomAllocation> Residents { get; set; } = Array.Empty<RoomAllocation>();

    public IReadOnlyList<RankedApplicantViewModel> RankedApplicants { get; set; }
        = Array.Empty<RankedApplicantViewModel>();

    public string RuleDescription { get; set; } = string.Empty;

    /// <summary>Recently decided requests for this room, for context.</summary>
    public IReadOnlyList<AllocationRequest> DecidedRequests { get; set; } = Array.Empty<AllocationRequest>();

    // ---------------- Viewer context ----------------

    public bool IsAuthenticated { get; set; }

    public bool IsStudent { get; set; }

    /// <summary>False when the profile is incomplete; <see cref="BlockReason"/> explains why.</summary>
    public bool CanApplyIndividually { get; set; }

    /// <summary>True when the viewer leads an application-ready group that fits this room.</summary>
    public bool CanApplyAsGroup { get; set; }

    public int? EligibleGroupId { get; set; }

    public string? EligibleGroupName { get; set; }

    public int EligibleGroupSize { get; set; }

    public bool ViewerHasPendingRequest { get; set; }

    public bool ViewerLivesHere { get; set; }

    /// <summary>Why the apply buttons are hidden or disabled, shown as an alert.</summary>
    public string? BlockReason { get; set; }
}

/// <summary>Create/edit form for a room (provost only).</summary>
public class RoomEditViewModel
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Hall")]
    public int HallId { get; set; }

    [Required(ErrorMessage = "Enter a room number.")]
    [StringLength(20)]
    [Display(Name = "Room Number")]
    public string RoomNumber { get; set; } = string.Empty;

    [Range(0, 50)]
    [Display(Name = "Floor")]
    public int Floor { get; set; } = 1;

    [Range(1, 20, ErrorMessage = "Capacity must be between 1 and 20 beds.")]
    [Display(Name = "Capacity (beds)")]
    public int Capacity { get; set; } = 1;

    [Display(Name = "Room Type")]
    public RoomType RoomType { get; set; } = RoomType.Single;

    [Range(0, 100000)]
    [Display(Name = "Monthly Rent")]
    public decimal MonthlyRent { get; set; }

    [Display(Name = "Attached Bathroom")]
    public bool HasAttachedBathroom { get; set; }

    [Display(Name = "Balcony")]
    public bool HasBalcony { get; set; }

    [StringLength(500)]
    [Display(Name = "Notes")]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    [Display(Name = "Open for Allocation")]
    public bool IsActive { get; set; } = true;

    /// <summary>Beds already taken — the form refuses to shrink capacity below this.</summary>
    public int OccupiedBeds { get; set; }

    public IReadOnlyList<Hall> Halls { get; set; } = Array.Empty<Hall>();

    public bool IsNew => Id == 0;
}
