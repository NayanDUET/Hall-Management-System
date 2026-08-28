using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;

namespace SHMS.Web.ViewModels;

/// <summary>Editable student profile. The CGPA here is the merit signal for every application.</summary>
public class ProfileViewModel
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(120, MinimumLength = 3)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your university student ID.")]
    [StringLength(30, MinimumLength = 3)]
    [Display(Name = "Student ID")]
    public string StudentId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your department.")]
    [StringLength(100)]
    [Display(Name = "Department")]
    public string Department { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your current semester.")]
    [Range(1, 12, ErrorMessage = "Semester must be between 1 and 12.")]
    [Display(Name = "Semester")]
    public int? Semester { get; set; }

    [Range(1, 6, ErrorMessage = "Year must be between 1 and 6.")]
    [Display(Name = "Year of Study")]
    public int? Year { get; set; }

    [Required(ErrorMessage = "Enter your CGPA — applications are ranked on it.")]
    [Range(0.00, 4.00, ErrorMessage = "CGPA must be between 0.00 and 4.00.")]
    [Display(Name = "CGPA (out of 4.00)")]
    public decimal? CGPA { get; set; }

    [StringLength(30)]
    [Display(Name = "Phone Number")]
    [Phone]
    public string? PhoneNumber { get; set; }

    [StringLength(500)]
    [Display(Name = "Home Address")]
    [DataType(DataType.MultilineText)]
    public string? HomeAddress { get; set; }

    // ---------------- Read-only context ----------------

    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    public bool ProfileCompleted { get; set; }

    /// <summary>The student's current bed, if they have one.</summary>
    public RoomAllocation? CurrentAllocation { get; set; }

    public bool IsHoused => CurrentAllocation is not null;
}

/// <summary>Change-password form.</summary>
public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a new password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Passwords must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
