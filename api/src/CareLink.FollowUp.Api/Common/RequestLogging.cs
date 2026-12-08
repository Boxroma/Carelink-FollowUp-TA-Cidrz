using System.Diagnostics;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace CareLink.FollowUp.Api.Common;

// Gives every request a correlation id and writes one log line per request.
//
// - The id comes from the caller's X-Correlation-Id header if it looks safe,
//   otherwise a new one is made. It is returned in the response header, put in
//   every error body (via HttpContext.TraceIdentifier) and attached to every
//   log line written while the request runs (via a logging scope).
// - The request line logs method, path, status, duration, user name and role.
//   It never logs the query string, body, headers or tokens: those can hold
//   patient details or credentials.
public partial class RequestLogging(RequestDelegate next, ILogger<RequestLogging> logger)
{
    public const string Header = "X-Correlation-Id";

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex SafeId();

    public async Task InvokeAsync(HttpContext http)
    {
        var incoming = http.Request.Headers[Header].ToString();
        var correlationId = SafeId().IsMatch(incoming) ? incoming : Guid.NewGuid().ToString("N")[..12];

        http.TraceIdentifier = correlationId;
        http.Response.Headers[Header] = correlationId;

        using var scope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId });
        var timer = Stopwatch.StartNew();
        try
        {
            await next(http);
        }
        finally
        {
            logger.LogInformation(
                "{Method} {Path} -> {StatusCode} in {ElapsedMs} ms (user {UserName}, role {Role})",
                http.Request.Method,
                http.Request.Path.Value,
                http.Response.StatusCode,
                timer.ElapsedMilliseconds,
                http.User.Identity?.Name ?? "anonymous",
                http.User.FindFirstValue(ClaimTypes.Role) ?? "none");
        }
    }
}
