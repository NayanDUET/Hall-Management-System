using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SHMS.Web.Models;


public class Hall
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Hall Name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Short code used in room labels, e.g. "BSH" for Bangabandhu Sheikh Hall.</summary>
    [Required]
    [StringLength(20)]
    [Display(Name = "Hall Code")]
    public string Code { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Address")]
    public string? Address { get; set; }

    [Range(1, 50)]
    [Display(Name = "Total Floors")]
    public int TotalFloors { get; set; } = 1;

    [StringLength(120)]
    [Display(Name = "Provost Name")]
    public string? ProvostName { get; set; }

    [StringLength(120)]
    [Display(Name = "Contact Email")]
    [EmailAddress]
    public string? ContactEmail { get; set; }

    [StringLength(30)]
    [Display(Name = "Contact Phone")]
    public string? ContactPhone { get; set; }

    [StringLength(1000)]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Room> Rooms { get; set; } = new List<Room>();

    // ---------------- Computed (not mapped) ----------------

    /// <summary>Total beds across active rooms. Requires <see cref="Rooms"/> to be loaded.</summary>
    [NotMapped]
    public int TotalBeds => Rooms.Where(r => r.IsActive).Sum(r => r.Capacity);

    /// <summary>Beds currently held. Requires Rooms and their Allocations to be loaded.</summary>
    [NotMapped]
    public int OccupiedBeds => Rooms.Where(r => r.IsActive).Sum(r => r.OccupiedBeds);

    /// <summary>Beds still free across the whole hall.</summary>
    [NotMapped]
    public int AvailableBeds => Math.Max(0, TotalBeds - OccupiedBeds);
}
