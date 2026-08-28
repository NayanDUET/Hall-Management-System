using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;

namespace SHMS.Web.ViewModels;

/// <summary>The student's groups page: what they lead, what they belong to, and open invitations.</summary>
public class GroupIndexViewModel
{
    /// <summary>Groups where the viewer is the leader.</summary>
    public IReadOnlyList<StudentGroup> LedGroups { get; set; } = Array.Empty<StudentGroup>();

    /// <summary>Groups the viewer has accepted but does not lead.</summary>
    public IReadOnlyList<StudentGroup> MemberGroups { get; set; } = Array.Empty<StudentGroup>();

    /// <summary>Invitations awaiting the viewer's response.</summary>
    public IReadOnlyList<GroupMember> PendingInvitations { get; set; } = Array.Empty<GroupMember>();

    /// <summary>False when the viewer already has a live group or a room.</summary>
    public bool CanCreateGroup { get; set; }

    public string? CannotCreateReason { get; set; }
}

/// <summary>Form for creating a group.</summary>
public class CreateGroupViewModel
{
    [Required(ErrorMessage = "Give your group a name.")]
    [StringLength(100, MinimumLength = 3)]
    [Display(Name = "Group Name")]
    public string Name { get; set; } = string.Empty;

    [Range(2, 20, ErrorMessage = "A group must target between 2 and 20 beds.")]
    [Display(Name = "How many beds will you need?")]
    public int TargetSize { get; set; } = 2;

    [StringLength(500)]
    [Display(Name = "Note (optional)")]
    [DataType(DataType.MultilineText)]
    public string? Note { get; set; }
}

/// <summary>Group detail page: roster, average CGPA, and the apply action.</summary>
public class GroupDetailsViewModel
{
    public StudentGroup Group { get; set; } = null!;

    public bool ViewerIsLeader { get; set; }

    /// <summary>The viewer's own membership row, used to offer Accept/Decline or Leave.</summary>
    public GroupMember? ViewerMembership { get; set; }

    /// <summary>Rooms with enough free beds for the accepted roster, offered in the apply dropdown.</summary>
    public IReadOnlyList<Room> EligibleRooms { get; set; } = Array.Empty<Room>();

    /// <summary>Pending or decided requests this group has made.</summary>
    public IReadOnlyList<AllocationRequest> Requests { get; set; } = Array.Empty<AllocationRequest>();

    /// <summary>Why the group cannot apply yet, if it cannot.</summary>
    public string? ApplyBlockReason { get; set; }

    [StringLength(30)]
    [Display(Name = "Student ID to invite")]
    public string? InviteStudentId { get; set; }
}
