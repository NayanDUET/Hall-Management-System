using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.ViewModels;

/// <summary>Complaint submission form.</summary>
public class ComplaintCreateViewModel
{
    [Required(ErrorMessage = "Give your complaint a short subject.")]
    [StringLength(150, MinimumLength = 5)]
    [Display(Name = "Subject")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe the problem.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Please write at least 10 characters.")]
    [Display(Name = "Details")]
    [DataType(DataType.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public ComplaintCategory Category { get; set; } = ComplaintCategory.Maintenance;

    [Display(Name = "Priority")]
    public ComplaintPriority Priority { get; set; } = ComplaintPriority.Medium;

    [Display(Name = "Related Room")]
    public int? RoomId { get; set; }

    [Display(Name = "Hide my name from other students")]
    public bool IsAnonymous { get; set; }

    /// <summary>Rooms offered in the dropdown — the student's own room first, then the rest.</summary>
    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();
}

/// <summary>Complaint list, used for both the student's own box and the provost's queue.</summary>
public class ComplaintListViewModel
{
    public IReadOnlyList<Complaint> Complaints { get; set; } = Array.Empty<Complaint>();

    /// <summary>True when rendering the provost view, which shows the author and triage actions.</summary>
    public bool IsAdminView { get; set; }

    [Display(Name = "Status")]
    public ComplaintStatus? StatusFilter { get; set; }

    [Display(Name = "Category")]
    public ComplaintCategory? CategoryFilter { get; set; }

    [Display(Name = "Priority")]
    public ComplaintPriority? PriorityFilter { get; set; }

    [Display(Name = "Search")]
    public string? Search { get; set; }

    public int OpenCount { get; set; }

    public int InProgressCount { get; set; }

    public int ResolvedCount { get; set; }

    public int UrgentOpenCount { get; set; }
}

/// <summary>Complaint detail page, with the provost's response form when applicable.</summary>
public class ComplaintDetailsViewModel
{
    public Complaint Complaint { get; set; } = null!;

    public bool CanRespond { get; set; }

    [Display(Name = "Status")]
    public ComplaintStatus Status { get; set; }

    [Display(Name = "Priority")]
    public ComplaintPriority Priority { get; set; }

    [StringLength(2000)]
    [Display(Name = "Response to the student")]
    [DataType(DataType.MultilineText)]
    public string? AdminResponse { get; set; }
}
