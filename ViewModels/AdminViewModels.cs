using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.ViewModels;

/// <summary>
/// The provost's landing page. The SRS requires that logging in drops the admin straight onto
/// the ranked feed of incoming requests, so the pending queue is embedded here rather than
/// living on a separate page.
/// </summary>
public class AdminDashboardViewModel
{
    public Hall? Hall { get; set; }

    /// <summary>Pending requests across all rooms, in queue order.</summary>
    public IReadOnlyList<PendingRequestViewModel> PendingRequests { get; set; }
        = Array.Empty<PendingRequestViewModel>();

    public string RuleDescription { get; set; } = string.Empty;

    // ---------------- Tiles ----------------

    public int TotalRooms { get; set; }

    public int TotalBeds { get; set; }

    public int OccupiedBeds { get; set; }

    public int FreeBeds => Math.Max(0, TotalBeds - OccupiedBeds);

    public int OccupancyPercent => TotalBeds == 0 ? 0 : (int)Math.Round(OccupiedBeds * 100.0 / TotalBeds);

    public int PendingRequestCount { get; set; }

    public int StudentCount { get; set; }

    public int HousedStudentCount { get; set; }

    public int OpenComplaintCount { get; set; }

    public int UrgentComplaintCount { get; set; }

    public int ActiveGroupCount { get; set; }

    /// <summary>Newest complaints, for the "needs attention" panel.</summary>
    public IReadOnlyList<Complaint> RecentComplaints { get; set; } = Array.Empty<Complaint>();

    /// <summary>Most recent approvals and rejections, for context.</summary>
    public IReadOnlyList<AllocationRequest> RecentDecisions { get; set; } = Array.Empty<AllocationRequest>();
}

/// <summary>
/// One row of the provost's pending feed, carrying everything needed to decide without
/// opening the detail page.
/// </summary>
public class PendingRequestViewModel
{
    public AllocationRequest Request { get; set; } = null!;

    /// <summary>Overall position in the global pending queue.</summary>
    public int GlobalPosition { get; set; }

    /// <summary>Position within the queue for this specific room.</summary>
    public int RoomPosition { get; set; }

    /// <summary>Free beds in the target room right now.</summary>
    public int RoomAvailableBeds { get; set; }

    /// <summary>False when the room can no longer fit this request — approval would be refused.</summary>
    public bool FitsInRoom => RoomAvailableBeds >= Request.BedsRequested;

    /// <summary>True when this is the top-ranked request for its room.</summary>
    public bool IsTopForRoom => RoomPosition == 1;

    /// <summary>Members whose CGPA has changed since they applied — worth a second look.</summary>
    public bool HasStaleSnapshot { get; set; }
}

/// <summary>Detailed review screen for a single request.</summary>
public class RequestReviewViewModel
{
    public AllocationRequest Request { get; set; } = null!;

    public Room Room { get; set; } = null!;

    public IReadOnlyList<RoomAllocation> CurrentResidents { get; set; } = Array.Empty<RoomAllocation>();

    /// <summary>The full public queue for this room, so the provost can see who else is waiting.</summary>
    public IReadOnlyList<RankedApplicantViewModel> RoomQueue { get; set; }
        = Array.Empty<RankedApplicantViewModel>();

    public int RoomAvailableBeds { get; set; }

    public bool CanApprove { get; set; }

    public string? CannotApproveReason { get; set; }

    [StringLength(500)]
    [Display(Name = "Decision note (optional)")]
    [DataType(DataType.MultilineText)]
    public string? DecisionNote { get; set; }
}

/// <summary>Student register for the provost, with occupancy and merit at a glance.</summary>
public class StudentListViewModel
{
    public IReadOnlyList<StudentRowViewModel> Students { get; set; } = Array.Empty<StudentRowViewModel>();

    [Display(Name = "Search")]
    public string? Search { get; set; }

    [Display(Name = "Department")]
    public string? DepartmentFilter { get; set; }

    [Display(Name = "Housing")]
    public string? HousingFilter { get; set; }

    public IReadOnlyList<string> Departments { get; set; } = Array.Empty<string>();

    public int TotalStudents { get; set; }

    public int HousedCount { get; set; }

    public int UnhousedCount => Math.Max(0, TotalStudents - HousedCount);
}

/// <summary>One student in the provost's register.</summary>
public class StudentRowViewModel
{
    public ApplicationUser Student { get; set; } = null!;

    public RoomAllocation? CurrentAllocation { get; set; }

    public int PendingRequestCount { get; set; }

    public bool IsHoused => CurrentAllocation is not null;
}

/// <summary>Occupancy register: every active bed in the hall, with a release action.</summary>
public class AllocationRegisterViewModel
{
    public IReadOnlyList<RoomAllocation> Allocations { get; set; } = Array.Empty<RoomAllocation>();

    [Display(Name = "Floor")]
    public int? FloorFilter { get; set; }

    [Display(Name = "Search")]
    public string? Search { get; set; }

    [Display(Name = "Include past residents")]
    public bool IncludeVacated { get; set; }

    public IReadOnlyList<int> AvailableFloors { get; set; } = Array.Empty<int>();
}

/// <summary>Form for assigning a bed directly, bypassing the queue.</summary>
public class ManualAssignViewModel
{
    [Required(ErrorMessage = "Choose a room.")]
    [Display(Name = "Room")]
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Choose a student.")]
    [Display(Name = "Student")]
    public string StudentId { get; set; } = string.Empty;

    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();

    /// <summary>Students without an active bed — the only ones who can be assigned.</summary>
    public IReadOnlyList<ApplicationUser> UnhousedStudents { get; set; } = Array.Empty<ApplicationUser>();
}

/// <summary>Room management list for the provost.</summary>
public class RoomManagementViewModel
{
    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();

    public IReadOnlyDictionary<int, int> PendingCounts { get; set; } = new Dictionary<int, int>();

    [Display(Name = "Floor")]
    public int? FloorFilter { get; set; }

    [Display(Name = "Room Type")]
    public RoomType? TypeFilter { get; set; }

    [Display(Name = "Search")]
    public string? Search { get; set; }

    public IReadOnlyList<int> AvailableFloors { get; set; } = Array.Empty<int>();
}
