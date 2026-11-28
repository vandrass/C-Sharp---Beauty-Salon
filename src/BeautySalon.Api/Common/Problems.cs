using Microsoft.AspNetCore.Http.HttpResults;

namespace BeautySalon.Api.Common;

internal static class Problems
{
    public static ProblemHttpResult Conflict(string code, string detail) =>
        TypedResults.Problem(
            detail,
            statusCode: StatusCodes.Status409Conflict,
            title: "Conflict",
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
