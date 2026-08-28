using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace SHMS.Web.Models;

/// <summary>
/// Application user backed by ASP.NET Core Identity. A single user table holds both students
/// and provosts/admins; role membership decides which fields are meaningful.
/// The academic fields are nullable because an admin account never fills them in, and a student
/// completes them after registration.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// University-issued student number, e.g. "CSE-2021-014". Unique across students,
    /// and the handle used to invite peers into a group. Null for staff accounts.
    /// </summary>
    [StringLength(30)]
    [Display(Name = "Student ID")]
    public string? StudentId { get; set; }

    [StringLength(100)]
    [Display(Name = "Department")]
    public string? Department { get; set; }

    /// <summary>Current semester, 1-12 for a typical four-year programme.</summary>
    [Range(1, 12)]
    [Display(Name = "Semester")]
    public int? Semester { get; set; }

    /// <summary>Academic year of study, 1-6.</summary>
    [Range(1, 6)]
    [Display(Name = "Year")]
    public int? Year { get; set; }

    /// <summary>
    /// Cumulative Grade Point Average on a 4.00 scale. This is the merit signal that drives
    /// the entire allocation queue, so it is stored as decimal(3,2) rather than a float.
    /// </summary>
    [Range(0.00, 4.00)]
    [Display(Name = "CGPA")]
    public decimal? CGPA { get; set; }

    [StringLength(500)]
    [Display(Name = "Home Address")]
    public string? HomeAddress { get; set; }

    /// <summary>
    /// True once the student has supplied every field required to apply for a room.
    /// Recomputed by <see cref="RefreshProfileCompletion"/> whenever the profile is saved.
    /// </summary>
    [Display(Name = "Profile Completed")]
    public bool ProfileCompleted { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Registered On")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ---------------- Navigation ----------------

    /// <summary>Every bed this student has ever held, including vacated ones.</summary>
    public ICollection<RoomAllocation> Allocations { get; set; } = new List<RoomAllocation>();

    /// <summary>Requests this user personally submitted (individually or as group leader).</summary>
    public ICollection<AllocationRequest> SubmittedRequests { get; set; } = new List<AllocationRequest>();

    /// <summary>Rows tying this student to requests, including group requests led by someone else.</summary>
    public ICollection<AllocationRequestMember> RequestMemberships { get; set; } = new List<AllocationRequestMember>();

    /// <summary>Groups this student leads.</summary>
    public ICollection<StudentGroup> LedGroups { get; set; } = new List<StudentGroup>();

    /// <summary>Group invitations and memberships.</summary>
    public ICollection<GroupMember> GroupMemberships { get; set; } = new List<GroupMember>();

    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();

    // ---------------- Helpers ----------------

    /// <summary>
    /// A student may apply only once their identity and merit data are on file.
    /// Semester and Year are treated as interchangeable — supplying either is enough.
    /// </summary>
    public bool HasApplicationReadyProfile() =>
        !string.IsNullOrWhiteSpace(FullName)
        && !string.IsNullOrWhiteSpace(StudentId)
        && !string.IsNullOrWhiteSpace(Department)
        && (Semester.HasValue || Year.HasValue)
        && CGPA.HasValue;

    /// <summary>Recomputes and stores <see cref="ProfileCompleted"/>.</summary>
    public void RefreshProfileCompletion() => ProfileCompleted = HasApplicationReadyProfile();

    /// <summary>"Nayan Ahmed (CSE-2021-014)" — used in dropdowns and rank lists.</summary>
    [NotMapped]
    public string DisplayLabel =>
        string.IsNullOrWhiteSpace(StudentId) ? FullName : $"{FullName} ({StudentId})";
}
