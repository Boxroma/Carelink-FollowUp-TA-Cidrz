namespace CareLink.FollowUp.Api.Common;

// The one error shape the API returns (candidate pack 15.2):
// { "error": { "code": "...", "message": "...", "correlation_id": "..." } }
public record ApiErrorBody(string Code, string Message, string CorrelationId);
public record ApiErrorEnvelope(ApiErrorBody Error);

public static class ApiError
{
    public static IResult Create(HttpContext http, int status, string code, string message) =>
        Results.Json(
            new ApiErrorEnvelope(new ApiErrorBody(code, message, http.TraceIdentifier)),
            statusCode: status);

    public static IResult Validation(HttpContext http, string message) =>
        Create(http, StatusCodes.Status400BadRequest, "VALIDATION_FAILED", message);

    public static IResult NotFound(HttpContext http, string message) =>
        Create(http, StatusCodes.Status404NotFound, "NOT_FOUND", message);

    public static IResult Forbidden(HttpContext http, string message) =>
        Create(http, StatusCodes.Status403Forbidden, "FORBIDDEN", message);

    public static IResult Internal(HttpContext http) =>
        Create(http, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR",
            "Something went wrong on our side. Quote the correlation id when reporting it.");
}
