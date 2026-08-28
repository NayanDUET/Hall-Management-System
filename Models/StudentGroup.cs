using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SHMS.Web.Models.Enums;

namespace SHMS.Web.Models;

/// <summary>
/// A student-formed team that applies for a multi-bed room together. The leader creates the group
/// and invites peers by Student ID; only members who have <see cref="GroupMemberStatus.Accepted"/>
/// count toward the group's size and average CGPA.
/// </summary>
public class StudentGroup
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Group Name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>The student who created the group. Always also a GroupMember with IsLeader = true.</summary>
    [Required]
    [Display(Name = "Group Leader")]
    public string LeaderId { get; set; } = string.Empty;

    /// <summary>
    /// How many beds the leader intends to fill, which bounds how many invitations may be sent.
    /// Kept separate from accepted-member count so the group can be sized before anyone replies.
    /// </summary>
    [Range(2, 20)]
    [Display(Name = "Target Size (beds)")]
    public int TargetSize { get; set; } = 2;

    [Display(Name = "Status")]
    public GroupStatus Status { get; set; } = GroupStatus.Forming;

    [StringLength(500)]
    [Display(Name = "Note")]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? DisbandedAt { get; set; }

    // ---------------- Navigation ----------------

    public ApplicationUser? Leader { get; set; }

    public ICollection<GroupMember> Members { get; set; } = new List<GroupMember>();

    public ICollection<AllocationRequest> AllocationRequests { get; set; } = new List<AllocationRequest>();

    // ---------------- Computed (not mapped) ----------------

    /// <summary>Members who accepted — the ones who would actually be housed.</summary>
    [NotMapped]
    public IEnumerable<GroupMember> AcceptedMembers =>
        Members.Where(m => m.Status == GroupMemberStatus.Accepted);

    [NotMapped]
    public int AcceptedCount => Members.Count(m => m.Status == GroupMemberStatus.Accepted);

    [NotMapped]
    public int PendingInviteCount => Members.Count(m => m.Status == GroupMemberStatus.Invited);

    /// <summary>
    /// The group's merit score: the mean CGPA of accepted members, as specified in the SRS.
    /// Null when no accepted member has a CGPA on file.
    /// </summary>
    [NotMapped]
    public decimal? AverageCgpa
    {
        get
        {
            var scores = AcceptedMembers
                .Where(m => m.Student?.CGPA is not null)
                .Select(m => m.Student!.CGPA!.Value)
                .ToList();

            return scores.Count == 0 ? null : Math.Round(scores.Average(), 2, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// A group may apply once every invitation is answered, at least two members accepted,
    /// and every accepted member has a complete profile.
    /// </summary>
    [NotMapped]
    public bool CanApply =>
        Status is GroupStatus.Forming or GroupStatus.Ready
        && PendingInviteCount == 0
        && AcceptedCount >= 2
        && AcceptedMembers.All(m => m.Student is not null && m.Student.HasApplicationReadyProfile());

    [NotMapped]
    public string StatusBadgeClass => Status switch
    {
        GroupStatus.Forming => "bg-secondary",
        GroupStatus.Ready => "bg-info text-dark",
        GroupStatus.Applied => "bg-warning text-dark",
        GroupStatus.Allocated => "bg-success",
        GroupStatus.Disbanded => "bg-dark",
        _ => "bg-secondary"
    };
}
