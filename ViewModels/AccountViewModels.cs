using System.ComponentModel.DataAnnotations;

namespace SHMS.Web.ViewModels;

/// <summary>Self-registration form. Students only — provost accounts are seeded or promoted.</summary>
public class RegisterViewModel
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(120, MinimumLength = 3)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your university student ID.")]
    [StringLength(30, MinimumLength = 3)]
    [Display(Name = "Student ID")]
    public string StudentId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "That does not look like a valid email address.")]
    [StringLength(150)]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Passwords must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Department")]
    public string? Department { get; set; }

    [Range(1, 12, ErrorMessage = "Semester must be between 1 and 12.")]
    [Display(Name = "Semester")]
    public int? Semester { get; set; }

    [Range(0.00, 4.00, ErrorMessage = "CGPA must be between 0.00 and 4.00.")]
    [Display(Name = "CGPA (out of 4.00)")]
    public decimal? CGPA { get; set; }
}

/// <summary>Sign-in form.</summary>
public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    /// <summary>Where to send the user after a successful sign-in.</summary>
    public string? ReturnUrl { get; set; }
}
