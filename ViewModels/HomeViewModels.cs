using SHMS.Web.Models;

namespace SHMS.Web.ViewModels;


public class HomeIndexViewModel
{
    public Hall? Hall { get; set; }

    public IReadOnlyList<Notice> Notices { get; set; } = Array.Empty<Notice>();

    public string RuleDescription { get; set; } = string.Empty;

    // ---------------- Hall summary ----------------

    public int TotalRooms { get; set; }

    public int TotalBeds { get; set; }

    public int OccupiedBeds { get; set; }

    public int FreeBeds => Math.Max(0, TotalBeds - OccupiedBeds);

    public int OccupancyPercent => TotalBeds == 0 ? 0 : (int)Math.Round(OccupiedBeds * 100.0 / TotalBeds);

    public int VacantRoomCount { get; set; }

    // ---------------- Signed-in student context ----------------

    public bool IsStudent { get; set; }

    public ApplicationUser? CurrentUser { get; set; }

    public RoomAllocation? CurrentAllocation { get; set; }

    public int PendingRequestCount { get; set; }

    public int PendingInvitationCount { get; set; }

    public int OpenComplaintCount { get; set; }

    public StudentGroup? ActiveGroup { get; set; }

    public bool ProfileIncomplete { get; set; }

    public bool IsHoused => CurrentAllocation is not null;
}

/// <summary>Error page model.</summary>
public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    public int? StatusCode { get; set; }

    public string? Message { get; set; }
}
