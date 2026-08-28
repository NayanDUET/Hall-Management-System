using System.ComponentModel.DataAnnotations;

namespace SHMS.Web.Models;

/// <summary>
/// One student covered by an <see cref="AllocationRequest"/>, with the CGPA captured at submission.
///
/// <para>The snapshot exists so the public rank list stays honest: the score that won a bed is the
/// score that was on file when the bid was placed, not whatever the profile says today.</para>
/// </summary>
public class AllocationRequestMember
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Request")]
    public int AllocationRequestId { get; set; }

    [Required]
    [Display(Name = "Student")]
    public string StudentId { get; set; } = string.Empty;

    /// <summary>CGPA as it stood when the request was submitted.</summary>
    [Range(0.00, 4.00)]
    [Display(Name = "CGPA at Application")]
    public decimal CgpaSnapshot { get; set; }

    /// <summary>Department at submission time, kept for the provost's review screen.</summary>
    [StringLength(100)]
    [Display(Name = "Department")]
    public string? DepartmentSnapshot { get; set; }

    [Display(Name = "Semester")]
    public int? SemesterSnapshot { get; set; }

    /// <summary>True for the student who submitted the request (group leader or lone applicant).</summary>
    [Display(Name = "Is Applicant / Leader")]
    public bool IsLeader { get; set; }

    // ---------------- Navigation ----------------

    public AllocationRequest? AllocationRequest { get; set; }

    public ApplicationUser? Student { get; set; }
}
