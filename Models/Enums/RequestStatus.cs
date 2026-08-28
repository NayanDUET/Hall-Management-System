namespace SHMS.Web.Models.Enums;

/// <summary>Lifecycle of an allocation request.</summary>
public enum RequestStatus
{
    /// <summary>Awaiting provost decision; appears on the public rank list.</summary>
    Pending = 0,

    /// <summary>Approved — beds were assigned.</summary>
    Approved = 1,

    /// <summary>Explicitly rejected by the provost.</summary>
    Rejected = 2,

    /// <summary>Withdrawn by the student or group leader.</summary>
    Cancelled = 3,

    /// <summary>
    /// Automatically invalidated: the applicant was housed elsewhere, or the room filled up
    /// and can no longer accommodate the requested number of beds.
    /// </summary>
    Superseded = 4
}
