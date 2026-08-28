namespace SHMS.Web.Services;

/// <summary>
/// Outcome of a domain operation. Used instead of exceptions for expected, user-facing failures
/// (room already full, profile incomplete) so controllers can surface the message directly.
/// </summary>
public sealed class OperationResult
{
    private OperationResult(bool succeeded, string? error, string? successMessage)
    {
        Succeeded = succeeded;
        Error = error;
        SuccessMessage = successMessage;
    }

    public bool Succeeded { get; }

    /// <summary>Human-readable reason the operation failed. Null on success.</summary>
    public string? Error { get; }

    /// <summary>Optional confirmation text to show the user. Null on failure.</summary>
    public string? SuccessMessage { get; }

    public static OperationResult Ok(string? message = null) => new(true, null, message);

    public static OperationResult Fail(string error) => new(false, error, null);
}

/// <summary>
/// Result of submitting an allocation request; carries the new request id so the controller
/// can redirect straight to the room's rank list.
/// </summary>
public sealed class SubmissionResult
{
    private SubmissionResult(bool succeeded, string? error, int requestId, string? successMessage)
    {
        Succeeded = succeeded;
        Error = error;
        RequestId = requestId;
        SuccessMessage = successMessage;
    }

    public bool Succeeded { get; }

    public string? Error { get; }

    public string? SuccessMessage { get; }

    /// <summary>Id of the created request, or 0 when the submission failed.</summary>
    public int RequestId { get; }

    public static SubmissionResult Ok(int requestId, string? message = null) =>
        new(true, null, requestId, message);

    public static SubmissionResult Fail(string error) => new(false, error, 0, null);
}
