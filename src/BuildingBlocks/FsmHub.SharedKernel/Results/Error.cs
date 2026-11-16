namespace FsmHub.SharedKernel.Results;

public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests,
}

/// <summary>
/// Erreur métier. <see cref="Code"/> est stable et destiné au frontend (traductions, logique) ;
/// <see cref="Message"/> est lisible par un humain.
/// </summary>
public sealed record Error(string Code, string Message, ErrorType Type)
{
    /// <summary>Données complémentaires exposées dans le ProblemDetails (ex : nextAllowedAt).</summary>
    public IReadOnlyDictionary<string, object?>? Metadata { get; init; }

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error TooManyRequests(string code, string message, TimeSpan retryAfter) =>
        new(code, message, ErrorType.TooManyRequests)
        {
            Metadata = new Dictionary<string, object?> { ["retryAfterSeconds"] = (int)Math.Ceiling(retryAfter.TotalSeconds) },
        };

    public Error With(string key, object? value)
    {
        var metadata = Metadata is null ? new Dictionary<string, object?>() : new Dictionary<string, object?>(Metadata);
        metadata[key] = value;
        return this with { Metadata = metadata };
    }
}
