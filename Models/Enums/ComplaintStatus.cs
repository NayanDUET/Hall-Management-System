namespace SHMS.Web.Models.Enums;

/// <summary>Workflow state of a complaint.</summary>
public enum ComplaintStatus
{
    Open = 0,
    InProgress = 1,
    Resolved = 2,
    Rejected = 3,
    Closed = 4
}
