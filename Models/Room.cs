using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// A physical room containing <see cref="Capacity"/> beds. Occupancy is never stored as a counter —
/// it is always derived from the active <see cref="RoomAllocation"/> rows so the number cannot
/// drift out of sync with reality.
/// </summary>
public class Room
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Hall")]
    public int HallId { get; set; }

    [Required]
    [StringLength(20)]
    [Display(Name = "Room Number")]
    public string RoomNumber { get; set; } = string.Empty;

    [Range(0, 50)]
    [Display(Name = "Floor")]
    public int Floor { get; set; }

    /// <summary>Number of beds. Drives how many students an application may house at once.</summary>
    [Range(1, 20)]
    [Display(Name = "Capacity (beds)")]
    public int Capacity { get; set; } = 1;

    [Display(Name = "Room Type")]
    public RoomType RoomType { get; set; } = RoomType.Single;

    [Range(0, 100000)]
    [Display(Name = "Monthly Rent")]
    [DataType(DataType.Currency)]
    public decimal MonthlyRent { get; set; }

    [Display(Name = "Has Attached Bathroom")]
    public bool HasAttachedBathroom { get; set; }

    [Display(Name = "Has Balcony")]
    public bool HasBalcony { get; set; }

    [StringLength(500)]
    [Display(Name = "Notes")]
    public string? Description { get; set; }

    /// <summary>
    /// False when the room is withdrawn from the pool (renovation, condemned, staff use).
    /// Inactive rooms stay visible in the directory but cannot receive applications.
    /// </summary>
    [Display(Name = "Available for Allocation")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ---------------- Navigation ----------------

    public Hall? Hall { get; set; }

    /// <summary>All allocations ever made for this room, active and historical.</summary>
    public ICollection<RoomAllocation> Allocations { get; set; } = new List<RoomAllocation>();

    public ICollection<AllocationRequest> AllocationRequests { get; set; } = new List<AllocationRequest>();

    // ---------------- Computed (not mapped) ----------------

    /// <summary>Beds currently held. Requires <see cref="Allocations"/> to be loaded.</summary>
    [NotMapped]
    public int OccupiedBeds => Allocations.Count(a => a.IsActive);

    /// <summary>Beds a new applicant could take. Never negative.</summary>
    [NotMapped]
    public int AvailableBeds => Math.Max(0, Capacity - OccupiedBeds);

    [NotMapped]
    public bool IsFull => AvailableBeds == 0;

    [NotMapped]
    public bool IsEmpty => OccupiedBeds == 0;

    /// <summary>"BSH-204" style label for display.</summary>
    [NotMapped]
    public string FullLabel => Hall is null ? RoomNumber : $"{Hall.Code}-{RoomNumber}";

    /// <summary>Human-readable occupancy state used for the directory badge.</summary>
    [NotMapped]
    public string OccupancyState =>
        !IsActive ? "Unavailable"
        : IsEmpty ? "Vacant"
        : IsFull ? "Full"
        : "Partially Filled";

    /// <summary>Bootstrap contextual class matching <see cref="OccupancyState"/>.</summary>
    [NotMapped]
    public string OccupancyBadgeClass =>
        !IsActive ? "bg-secondary"
        : IsEmpty ? "bg-success"
        : IsFull ? "bg-danger"
        : "bg-warning text-dark";

    /// <summary>Occupancy as a percentage, for the progress bar in the directory.</summary>
    [NotMapped]
    public int OccupancyPercent => Capacity == 0 ? 0 : (int)Math.Round(OccupiedBeds * 100.0 / Capacity);

    /// <summary>The students living here right now, in allocation order.</summary>
    [NotMapped]
    public IEnumerable<RoomAllocation> CurrentResidents =>
        Allocations.Where(a => a.IsActive).OrderBy(a => a.AllocatedOn);

    /// <summary>
    /// A room with more than one bed can host a group application; a single cannot.
    /// </summary>
    [NotMapped]
    public bool SupportsGroupApplication => Capacity > 1;
}
