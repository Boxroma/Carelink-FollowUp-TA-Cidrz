using CareLink.FollowUp.Api.Auth;
using CareLink.FollowUp.Api.Common;

namespace CareLink.FollowUp.Api.FollowUp;

// Response shapes (candidate pack 15.3). JSON names are snake_case, set in Program.cs.
public record FollowUpItem(
    string Id,
    string PatientNumber,
    string FirstName,
    string LastName,
    string FacilityId,
    string FacilityName,
    DateOnly AppointmentDate,
    int DaysOverdue,
    string FollowUpStatus,
    string? PhoneNumber,
    DateTime? LastContactAttempt);   // UTC, serialised with a trailing Z as in the contract

public record FollowUpPage(int Page, int PageSize, long Total, List<FollowUpItem> Items);

public static class FollowUpEndpoints
{
    public static void MapFollowUpEndpoints(this IEndpointRouteBuilder app)
    {
        // Every follow-up endpoint needs a signed-in CLINICIAN or DISTRICT_OFFICER.
        // Facility-level rules are checked inside each endpoint (see Access).
        var group = app.MapGroup("/api/follow-up")
            .RequireAuthorization(p => p.RequireRole(Roles.Clinician, Roles.DistrictOfficer));
        group.MapGet("/", GetFollowUpList);
    }

    private static async Task<IResult> GetFollowUpList(
        HttpContext http, FollowUpRepository repo, CatClock clock, CancellationToken ct)
    {
        var (query, errors) = FollowUpQuery.Parse(http.Request.Query, clock.Today());
        if (query is null)
            return ApiError.Validation(http, string.Join("; ", errors));

        // Checked before the facility lookup, so a clinician can't probe which facility ids exist.
        if (!Access.CanRead(http.User, query.FacilityId))
            return ApiError.Forbidden(http, "You can only view your own facility's follow-up list");

        if (!await repo.FacilityExists(query.FacilityId, ct))
            return ApiError.NotFound(http, $"facility '{query.FacilityId}' was not found");

        var rows = await repo.GetPage(query, ct);

        var items = rows.Select(r => new FollowUpItem(
            r.Id.ToString(), r.PatientNumber, r.FirstName, r.LastName, r.FacilityId, r.FacilityName,
            r.AppointmentDate, r.DaysOverdue, r.FollowUpStatus, r.PhoneNumber, r.LastContactAttempt?.UtcDateTime)).ToList();

        // Known limitation: a page past the end has no rows, so total reads 0.
        var total = rows.Count > 0 ? rows[0].Total : 0;

        return Results.Ok(new FollowUpPage(query.Page, query.PageSize, total, items));
    }
}
