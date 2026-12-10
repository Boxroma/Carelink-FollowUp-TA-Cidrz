using System.Security.Claims;
using System.Text.Encodings.Web;
using CareLink.FollowUp.Api.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CareLink.FollowUp.Api.Auth;

public static class Roles
{
    public const string Clinician = "CLINICIAN";
    public const string DistrictOfficer = "DISTRICT_OFFICER";
}

// One entry of the "Auth:Tokens" config section: token -> who the caller is.
public class TokenUser
{
    public required string UserName { get; init; }
    public required string Role { get; init; }
    public string? FacilityId { get; init; }   // set for clinicians
}

// ASSESSMENT ONLY. Looks the bearer token up in configuration and turns it into
// claims. In production this handler is replaced by OIDC/JWT validation (e.g.
// Keycloak run by the Ministry); the endpoints only read claims, so they don't change.
public class StaticTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration config)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "StaticToken";
    public const string FacilityClaim = "facility_id";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal))
            return Task.FromResult(AuthenticateResult.NoResult());

        var token = header["Bearer ".Length..].Trim();
        var user = config.GetSection($"Auth:Tokens:{token}").Get<TokenUser>();
        if (user is null)
            return Task.FromResult(AuthenticateResult.Fail("Unknown token"));   // the token itself is never logged

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.Role),
        };
        if (user.FacilityId is not null)
            claims.Add(new Claim(FacilityClaim, user.FacilityId));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
    }

    // 401 and 403 use the same error shape as every other error.
    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        ApiError.Create(Context, StatusCodes.Status401Unauthorized, "UNAUTHORIZED",
            "A valid bearer token is required").ExecuteAsync(Context);

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        ApiError.Create(Context, StatusCodes.Status403Forbidden, "FORBIDDEN",
            "You do not have permission to do this").ExecuteAsync(Context);
}

// Facility-level rules, checked inside the endpoints because they depend on
// which facility the request is about.
public static class Access
{
    public static string? FacilityOf(ClaimsPrincipal user) => user.FindFirstValue(StaticTokenHandler.FacilityClaim);

    // Clinicians read their own facility; district officers read any facility.
    public static bool CanRead(ClaimsPrincipal user, string facilityId) =>
        user.IsInRole(Roles.DistrictOfficer) ||
        (user.IsInRole(Roles.Clinician) && FacilityOf(user) == facilityId);

    // Only clinicians write, and only for their own facility.
    public static bool CanWrite(ClaimsPrincipal user, string facilityId) =>
        user.IsInRole(Roles.Clinician) && FacilityOf(user) == facilityId;
}
