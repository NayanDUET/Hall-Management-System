using SHMS.Web.Models;

namespace SHMS.Web.Services;

/// <summary>
/// Owns the single definition of "who ranks above whom". Every screen that shows a queue —
/// the public per-room rank list and the provost's pending feed — must sort through this service
/// so the published ordering can never disagree with the ordering used to award beds.
/// </summary>
public interface IPriorityService
{
    /// <summary>Human-readable description of the active rule, shown to students for transparency.</summary>
    string RuleDescription { get; }

    /// <summary>Sorts an in-memory set of requests into queue order.</summary>
    IEnumerable<AllocationRequest> Rank(IEnumerable<AllocationRequest> requests);

    /// <summary>Applies queue order to a database query so SQL Server does the sorting.</summary>
    IOrderedQueryable<AllocationRequest> RankQuery(IQueryable<AllocationRequest> requests);

    /// <summary>Merit score for a lone applicant: their own CGPA.</summary>
    decimal ComputeIndividualScore(ApplicationUser student);

    /// <summary>
    /// Merit score for a group: the mean CGPA of its members, per the SRS formula
    /// (sum of CGPAs / member count), rounded to two decimals.
    /// </summary>
    decimal ComputeGroupScore(IEnumerable<decimal> memberCgpas);
}

/// <inheritdoc />
public class PriorityService : IPriorityService
{
    /// <inheritdoc />
    public string RuleDescription =>
        "Requests are ranked by number of beds filled (larger groups first), then by CGPA "
        + "(average CGPA for groups, highest first), then by whoever applied earliest.";

    /// <inheritdoc />
    /// <remarks>
    /// Deliberately delegates to <see cref="RankQuery"/> rather than repeating the sort keys. Two
    /// copies of the ordering is exactly how a published rank list drifts away from the ordering
    /// used to award beds, which is the one failure this system exists to prevent.
    /// </remarks>
    public IEnumerable<AllocationRequest> Rank(IEnumerable<AllocationRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);

        return RankQuery(requests.AsQueryable());
    }

    /// <inheritdoc />
    public IOrderedQueryable<AllocationRequest> RankQuery(IQueryable<AllocationRequest> requests) =>
        requests
            .OrderByDescending(r => r.BedsRequested)
            .ThenByDescending(r => r.PriorityScore)
            .ThenBy(r => r.SubmittedAt)
            .ThenBy(r => r.Id);

    /// <inheritdoc />
    public decimal ComputeIndividualScore(ApplicationUser student)
    {
        ArgumentNullException.ThrowIfNull(student);

        // A student without a CGPA cannot pass the profile-completeness gate, so reaching here
        // with a null means a caller skipped validation. Score 0 keeps them last rather than
        // throwing mid-request.
        return student.CGPA ?? 0m;
    }

    /// <inheritdoc />
    public decimal ComputeGroupScore(IEnumerable<decimal> memberCgpas)
    {
        ArgumentNullException.ThrowIfNull(memberCgpas);

        var scores = memberCgpas as IReadOnlyCollection<decimal> ?? memberCgpas.ToList();

        if (scores.Count == 0)
        {
            return 0m;
        }

        return Math.Round(scores.Sum() / scores.Count, 2, MidpointRounding.AwayFromZero);
    }
}
