using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// Join row between a <see cref="StudentGroup"/> and a student, carrying the invitation state.
/// A unique index on (StudentGroupId, StudentId) prevents duplicate invitations.
/// </summary>
public class GroupMember
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Group")]
    public int StudentGroupId { get; set; }

    [Required]
    [Display(Name = "Student")]
    public string StudentId { get; set; } = string.Empty;

    [Display(Name = "Invitation Status")]
    public GroupMemberStatus Status { get; set; } = GroupMemberStatus.Invited;

    /// <summary>True for the single row representing the group creator.</summary>
    [Display(Name = "Is Leader")]
    public bool IsLeader { get; set; }

    [Display(Name = "Invited At")]
    public DateTime InvitedAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Responded At")]
    public DateTime? RespondedAt { get; set; }

    // ---------------- Navigation ----------------

    public StudentGroup? Group { get; set; }

    public ApplicationUser? Student { get; set; }

    // ---------------- Computed (not mapped) ----------------

    [NotMapped]
    public string StatusBadgeClass => Status switch
    {
        GroupMemberStatus.Invited => "bg-warning text-dark",
        GroupMemberStatus.Accepted => "bg-success",
        GroupMemberStatus.Declined => "bg-danger",
        GroupMemberStatus.Removed => "bg-dark",
        GroupMemberStatus.Left => "bg-dark",
        _ => "bg-secondary"
    };

    /// <summary>Records an accept/decline response.</summary>
    public void Respond(bool accepted)
    {
        Status = accepted ? GroupMemberStatus.Accepted : GroupMemberStatus.Declined;
        RespondedAt = DateTime.UtcNow;
    }
}
