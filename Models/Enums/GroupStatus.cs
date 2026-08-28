namespace SHMS.Web.Models.Enums;

/// <summary>Lifecycle of a student-formed group.</summary>
public enum GroupStatus
{
    /// <summary>Leader is still inviting members; invitations outstanding.</summary>
    Forming = 0,

    /// <summary>All invitations answered and at least two members accepted.</summary>
    Ready = 1,

    /// <summary>Group has a pending allocation request.</summary>
    Applied = 2,

    /// <summary>Group was allocated a room.</summary>
    Allocated = 3,

    /// <summary>Leader disbanded the group.</summary>
    Disbanded = 4
}
