using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// A notice-board post. Only provosts/admins create these; everyone can read published ones.
/// </summary>
public class Notice
{
    public int Id { get; set; }

    [Required]
    [StringLength(200, MinimumLength = 3)]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(5000, MinimumLength = 5)]
    [Display(Name = "Content")]
    [DataType(DataType.MultilineText)]
    public string Content { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public NoticeCategory Category { get; set; } = NoticeCategory.General;

    /// <summary>Pinned notices sort to the top of the board regardless of date.</summary>
    [Display(Name = "Pin to Top")]
    public bool IsPinned { get; set; }

    /// <summary>Unpublished notices are drafts, visible only to admins.</summary>
    [Display(Name = "Published")]
    public bool IsPublished { get; set; } = true;

    [Display(Name = "Published At")]
    public DateTime PublishedAt { get; set; } = DateTime.UtcNow;

    /// <summary>After this moment the notice drops off the public board. Null means it never expires.</summary>
    [Display(Name = "Expires On")]
    [DataType(DataType.Date)]
    public DateTime? ExpiresAt { get; set; }

    [Display(Name = "Posted By")]
    public string? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    [Display(Name = "Views")]
    public int ViewCount { get; set; }

    // ---------------- Navigation ----------------

    public ApplicationUser? CreatedBy { get; set; }

    // ---------------- Computed (not mapped) ----------------

    [NotMapped]
    public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;

    /// <summary>Visible on the public board right now.</summary>
    [NotMapped]
    public bool IsLive => IsPublished && !IsExpired;

    [NotMapped]
    public string CategoryBadgeClass => Category switch
    {
        NoticeCategory.General => "bg-secondary",
        NoticeCategory.Allocation => "bg-primary",
        NoticeCategory.Maintenance => "bg-warning text-dark",
        NoticeCategory.Event => "bg-success",
        NoticeCategory.Examination => "bg-info text-dark",
        NoticeCategory.Emergency => "bg-danger",
        _ => "bg-secondary"
    };

    /// <summary>First ~160 characters, for the card preview on the board.</summary>
    [NotMapped]
    public string Excerpt =>
        Content.Length <= 160 ? Content : Content[..160].TrimEnd() + "…";
}
