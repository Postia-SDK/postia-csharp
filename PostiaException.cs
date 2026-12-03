namespace Postia;

/// <summary>
/// A field-level validation error returned in an RFC 9457 Problem Details response.
/// </summary>
/// <param name="Field">The name of the invalid field.</param>
/// <param name="Message">The validation error message.</param>
public sealed record PostiaFieldError(string Field, string Message);

/// <summary>
/// Exception thrown when the Postia API returns a non-success HTTP status code.
/// Parses RFC 9457 <c>application/problem+json</c> responses when present.
/// </summary>
public sealed class PostiaException : Exception
{
    /// <summary>HTTP status code returned by the API.</summary>
    public int Status { get; }

    /// <summary>RFC 9457 problem type URI.</summary>
    public string? Type { get; }

    /// <summary>Short, human-readable summary of the problem.</summary>
    public string? Title { get; }

    /// <summary>Human-readable explanation specific to this occurrence of the problem.</summary>
    public string? Detail { get; }

    /// <summary>Postia request identifier for support and debugging.</summary>
    public string? RequestId { get; }

    /// <summary>Field-level validation errors, if any.</summary>
    public IReadOnlyList<PostiaFieldError> Errors { get; }

    /// <summary>Suggested retry delay in seconds from the <c>Retry-After</c> header, if present.</summary>
    public int? RetryAfter { get; }

    /// <summary>Raw response body returned by the server.</summary>
    public string? RawBody { get; }

    /// <summary>
    /// Initializes a new <see cref="PostiaException"/> with RFC 9457 Problem Details fields.
    /// </summary>
    public PostiaException(
        int status,
        string? type = null,
        string? title = null,
        string? detail = null,
        string? requestId = null,
        IReadOnlyList<PostiaFieldError>? errors = null,
        int? retryAfter = null,
        string? rawBody = null,
        string? message = null,
        Exception? innerException = null)
        : base(message ?? BuildMessage(status, title, detail, requestId, errors), innerException)
    {
        Status = status;
        Type = type;
        Title = title;
        Detail = detail;
        RequestId = requestId;
        Errors = errors ?? Array.Empty<PostiaFieldError>();
        RetryAfter = retryAfter;
        RawBody = rawBody;
    }

    private static string BuildMessage(
        int status,
        string? title,
        string? detail,
        string? requestId,
        IReadOnlyList<PostiaFieldError>? errors)
    {
        var parts = new List<string> { $"[{status}]" };
        parts.Add(title ?? detail ?? "Postia API request failed");

        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(detail) && detail != title)
        {
            parts.Add($"- {detail}");
        }

        if (!string.IsNullOrWhiteSpace(requestId))
        {
            parts.Add($"(request_id: {requestId})");
        }

        if (errors is { Count: > 0 })
        {
            var joined = string.Join("; ", errors.Select(e => $"{e.Field}: {e.Message}"));
            parts.Add($"[{joined}]");
        }

        return string.Join(" ", parts);
    }
}
