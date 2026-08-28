namespace SHMS.Web.Constants;

/// <summary>
/// Canonical role names. Referenced from <c>[Authorize(Roles = ...)]</c> attributes, which require
/// compile-time constants, so these are <c>const</c> rather than static readonly.
/// </summary>
public static class Roles
{
    /// <summary>Hall Provost / system administrator — approves requests, manages rooms and notices.</summary>
    public const string Admin = "Admin";

    /// <summary>Resident or prospective resident.</summary>
    public const string Student = "Student";

    /// <summary>All roles seeded at startup.</summary>
    public static readonly string[] All = { Admin, Student };
}
