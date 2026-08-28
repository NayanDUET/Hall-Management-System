namespace SHMS.Web.Models.Enums;

/// <summary>State of an individual invitation inside a group.</summary>
public enum GroupMemberStatus
{
    Invited = 0,
    Accepted = 1,
    Declined = 2,
    Removed = 3,
    Left = 4
}
