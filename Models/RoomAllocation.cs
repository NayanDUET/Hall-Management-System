using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SHMS.Web.Models;

/// <summary>
/// One student holding one bed in one room. Rows are never deleted on move-out; instead
/// <see cref="IsActive"/> is cleared and <see cref="VacatedOn"/> stamped, which preserves
/// residency history while keeping occupancy queries simple.
/// A filtered unique index guarantees a student cannot hold two active beds at once.
/// </summary>
public class RoomAllocation
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Room")]
    public int RoomId { get; set; }

    [Required]
    [Display(Name = "Student")]
    public string StudentId { get; set; } = string.Empty;

    /// <summary>
    /// The approved request that produced this allocation. Null for allocations the provost
    /// created directly (manual override, legacy residents seeded into the system).
    /// </summary>
    [Display(Name = "Source Request")]
    public int? AllocationRequestId { get; set; }

    /// <summary>Optional bed identifier within the room, e.g. "A" or "Bunk-2".</summary>
    [StringLength(20)]
    [Display(Name = "Bed Label")]
    public string? BedLabel { get; set; }

    [Display(Name = "Allocated On")]
    [DataType(DataType.Date)]
    public DateTime AllocatedOn { get; set; } = DateTime.UtcNow;

    [Display(Name = "Vacated On")]
    [DataType(DataType.Date)]
    public DateTime? VacatedOn { get; set; }

    /// <summary>True while the student actually occupies the bed.</summary>
    [Display(Name = "Currently Occupying")]
    public bool IsActive { get; set; } = true;

    [StringLength(500)]
    [Display(Name = "Remarks")]
    public string? Remarks { get; set; }

    // ---------------- Navigation ----------------

    public Room? Room { get; set; }

    public ApplicationUser? Student { get; set; }

    public AllocationRequest? AllocationRequest { get; set; }

    // ---------------- Computed (not mapped) ----------------

    /// <summary>How long the student has lived (or did live) here.</summary>
    [NotMapped]
    public int DaysOccupied => (int)((VacatedOn ?? DateTime.UtcNow) - AllocatedOn).TotalDays;

    /// <summary>Clears the bed, stamping the vacate date.</summary>
    public void Vacate(string? reason = null)
    {
        IsActive = false;
        VacatedOn = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Remarks = reason;
        }
    }
}
