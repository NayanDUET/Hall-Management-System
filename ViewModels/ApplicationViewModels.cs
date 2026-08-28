using System.ComponentModel.DataAnnotations;
using SHMS.Web.Models;

namespace SHMS.Web.ViewModels;

/// <summary>Payload for an individual application, posted from the room detail page.</summary>
public class ApplyIndividualViewModel
{
    [Required]
    public int RoomId { get; set; }

    [StringLength(500)]
    [Display(Name = "Message to the provost (optional)")]
    [DataType(DataType.MultilineText)]
    public string? Note { get; set; }
}

/// <summary>Payload for a group application.</summary>
public class ApplyGroupViewModel
{
    [Required]
    public int GroupId { get; set; }

    [Required(ErrorMessage = "Choose a room.")]
    [Display(Name = "Room")]
    public int RoomId { get; set; }

    [StringLength(500)]
    [Display(Name = "Message to the provost (optional)")]
    [DataType(DataType.MultilineText)]
    public string? Note { get; set; }

    public string GroupName { get; set; } = string.Empty;

    public int GroupSize { get; set; }

    public decimal AverageCgpa { get; set; }

    public IReadOnlyList<Room> EligibleRooms { get; set; } = Array.Empty<Room>();
}

/// <summary>
/// "My applications" page. Shows the live rank position for each pending request so the student
/// can see where they stand without hunting through the directory.
/// </summary>
public class MyRequestsViewModel
{
    public IReadOnlyList<MyRequestRowViewModel> Requests { get; set; } = Array.Empty<MyRequestRowViewModel>();

    public RoomAllocation? CurrentAllocation { get; set; }

    public string RuleDescription { get; set; } = string.Empty;

    public bool IsHoused => CurrentAllocation is not null;
}

/// <summary>One row of the student's application history.</summary>
public class MyRequestRowViewModel
{
    public AllocationRequest Request { get; set; } = null!;

    /// <summary>1-based position in the room's queue; null once the request is decided.</summary>
    public int? RankPosition { get; set; }

    /// <summary>Total pending requests competing for the same room.</summary>
    public int Competitors { get; set; }

    /// <summary>True when the request submitter is the viewer, so Withdraw can be offered.</summary>
    public bool CanWithdraw { get; set; }
}
