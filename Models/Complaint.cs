using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// A grievance filed by a student through the complaint box. The provost triages it,
/// sets a status, and writes a response.
/// </summary>
public class Complaint
{
    public int Id { get; set; }

    /// <summary>
    /// Author of the complaint. Retained even when <see cref="IsAnonymous"/> is set — anonymity
    /// hides the name in the UI but the provost can still act on abuse.
    /// </summary>
    [Required]
    [Display(Name = "Student")]
    public string StudentId { get; set; } = string.Empty;

    /// <summary>Room the complaint concerns, if any. Defaults to the student's current room.</summary>
    [Display(Name = "Related Room")]
    public int? RoomId { get; set; }

    [Required]
    [StringLength(150, MinimumLength = 5)]
    [Display(Name = "Subject")]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 10)]
    [Display(Name = "Details")]
    [DataType(DataType.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public ComplaintCategory Category { get; set; } = ComplaintCategory.Other;

    [Display(Name = "Priority")]
    public ComplaintPriority Priority { get; set; } = ComplaintPriority.Medium;

    [Display(Name = "Status")]
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Open;

    /// <summary>Hides the student's identity from other students in listings.</summary>
    [Display(Name = "Submit Anonymously")]
    public bool IsAnonymous { get; set; }

    [Display(Name = "Submitted At")]
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Last Updated")]
    public DateTime? UpdatedAt { get; set; }

    [Display(Name = "Resolved At")]
    public DateTime? ResolvedAt { get; set; }

    [Display(Name = "Handled By")]
    public string? ResolvedById { get; set; }

    [StringLength(2000)]
    [Display(Name = "Provost Response")]
    [DataType(DataType.MultilineText)]
    public string? AdminResponse { get; set; }

    // ---------------- Navigation ----------------

    public ApplicationUser? Student { get; set; }

    public Room? Room { get; set; }

    public ApplicationUser? ResolvedBy { get; set; }

    // ---------------- Computed (not mapped) ----------------

    [NotMapped]
    public bool IsOpen => Status is ComplaintStatus.Open or ComplaintStatus.InProgress;

    /// <summary>Name to show, honouring the anonymity flag.</summary>
    [NotMapped]
    public string AuthorDisplayName =>
        IsAnonymous ? "Anonymous" : Student?.FullName ?? "Unknown";

    [NotMapped]
    public string PriorityBadgeClass => Priority switch
    {
        ComplaintPriority.Low => "bg-secondary",
        ComplaintPriority.Medium => "bg-info text-dark",
        ComplaintPriority.High => "bg-warning text-dark",
        ComplaintPriority.Urgent => "bg-danger",
        _ => "bg-secondary"
    };

    [NotMapped]
    public string StatusBadgeClass => Status switch
    {
        ComplaintStatus.Open => "bg-warning text-dark",
        ComplaintStatus.InProgress => "bg-primary",
        ComplaintStatus.Resolved => "bg-success",
        ComplaintStatus.Rejected => "bg-danger",
        ComplaintStatus.Closed => "bg-secondary",
        _ => "bg-secondary"
    };

    /// <summary>Days the complaint has been open, for the ageing column.</summary>
    [NotMapped]
    public int AgeInDays => (int)((ResolvedAt ?? DateTime.UtcNow) - SubmittedAt).TotalDays;
}
