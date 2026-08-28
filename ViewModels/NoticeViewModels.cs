using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.ViewModels;

/// <summary>The notice board.</summary>
public class NoticeListViewModel
{
    public IReadOnlyList<Notice> Notices { get; set; } = Array.Empty<Notice>();

    /// <summary>Admins additionally see drafts and expired notices, plus edit controls.</summary>
    public bool IsAdminView { get; set; }

    [Display(Name = "Category")]
    public NoticeCategory? CategoryFilter { get; set; }

    [Display(Name = "Search")]
    public string? Search { get; set; }
}

/// <summary>Create/edit form for a notice (provost only).</summary>
public class NoticeEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Enter a title.")]
    [StringLength(200, MinimumLength = 3)]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the notice text.")]
    [StringLength(5000, MinimumLength = 5)]
    [Display(Name = "Content")]
    [DataType(DataType.MultilineText)]
    public string Content { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public NoticeCategory Category { get; set; } = NoticeCategory.General;

    [Display(Name = "Pin to the top of the board")]
    public bool IsPinned { get; set; }

    [Display(Name = "Publish immediately")]
    public bool IsPublished { get; set; } = true;

    [Display(Name = "Expires on (optional)")]
    [DataType(DataType.Date)]
    public DateTime? ExpiresAt { get; set; }

    public bool IsNew => Id == 0;
}
