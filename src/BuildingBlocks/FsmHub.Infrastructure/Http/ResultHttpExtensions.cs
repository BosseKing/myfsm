using FsmHub.SharedKernel.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FsmHub.Infrastructure.Http;

public static class ResultHttpExtensions
{
    /// <summary>Convertit une erreur métier en ProblemDetails (RFC 9457) avec un champ "code" stable.</summary>
    public static ProblemHttpResult ToProblem(this Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status500InternalServerError,
        };

        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };
        if (error.Metadata is not null)
        {
            foreach (var (key, value) in error.Metadata)
            {
                extensions[key] = value;
            }
        }

        return TypedResults.Problem(detail: error.Message, statusCode: status, title: error.Code, extensions: extensions);
    }
}
