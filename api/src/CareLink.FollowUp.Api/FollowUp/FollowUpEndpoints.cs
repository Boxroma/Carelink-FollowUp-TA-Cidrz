using System.Text.Json;
using CareLink.FollowUp.Api.Auth;
using CareLink.FollowUp.Api.Common;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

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

// Body of POST /api/follow-up/{id}/contacted.
public record ContactedRequest(DateTimeOffset? ContactedAt, string? Note);

public static class FollowUpEndpoints
{
    public static void MapFollowUpEndpoints(this IEndpointRouteBuilder app)
    {
        // Every follow-up endpoint needs a signed-in CLINICIAN or DISTRICT_OFFICER.
        // Facility-level rules are checked inside each endpoint (see Access).
        var group = app.MapGroup("/api/follow-up")
            .RequireAuthorization(p => p.RequireRole(Roles.Clinician, Roles.DistrictOfficer));
        group.MapGet("/", GetFollowUpList);
        group.MapPost("/{id}/contacted", RecordContactAttempt);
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

        var (rows, total) = await repo.GetPage(query, ct);

        var items = rows.Select(r => new FollowUpItem(
            r.Id.ToString(), r.PatientNumber, r.FirstName, r.LastName, r.FacilityId, r.FacilityName,
            r.AppointmentDate, r.DaysOverdue, r.FollowUpStatus, r.PhoneNumber, r.LastContactAttempt?.UtcDateTime)).ToList();

        return Results.Ok(new FollowUpPage(query.Page, query.PageSize, total, items));
    }

    public const int MaxNoteLength = 1000;

    public const string IdempotencyHeader = "Idempotency-Key";

    // Records one contact attempt for a patient on the follow-up list. {id} is the
    // patient id returned by GET. Returns 204 with no body on success.
    //
    // Safe to replay: the client may send a UUID in the Idempotency-Key header,
    // which becomes the contact attempt's id. Sending the same request again
    // returns 204 without a second record; reusing the key for a different
    // contact returns 409. The header is optional here (production would require it).
    private static async Task<IResult> RecordContactAttempt(
        string id, HttpContext http, FollowUpRepository repo, TimeProvider time,
        IOptions<JsonOptions> json, CancellationToken ct)
    {
        // District officers can read but never write; refuse before touching data.
        if (!http.User.IsInRole(Roles.Clinician))
            return ApiError.Forbidden(http, "Only clinicians can record contact attempts");

        // Read the body by hand so malformed JSON gets our error shape, not the framework's.
        ContactedRequest? body;
        try
        {
            body = await http.Request.ReadFromJsonAsync<ContactedRequest>(json.Value.SerializerOptions, ct);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return ApiError.Validation(http, "Request body must be JSON: { \"contacted_at\": \"<ISO timestamp>\", \"note\": \"<string>\" }");
        }

        var errors = new List<string>();
        var rawKey = http.Request.Headers[IdempotencyHeader].ToString();
        Guid? idempotencyKey = null;
        if (rawKey.Length > 0)
        {
            if (Guid.TryParse(rawKey, out var key))
                idempotencyKey = key;
            else
                errors.Add($"{IdempotencyHeader} must be a UUID");
        }
        if (body?.ContactedAt is null)
            errors.Add("contacted_at is required");
        else if (body.ContactedAt > time.GetUtcNow().AddMinutes(5))   // small allowance for clock drift
            errors.Add("contacted_at cannot be in the future");
        if (body?.Note is { Length: > MaxNoteLength })
            errors.Add($"note must be at most {MaxNoteLength} characters");
        if (errors.Count > 0)
            return ApiError.Validation(http, string.Join("; ", errors));

        // A malformed id can't match a patient, so it is a 404 like any unknown id.
        if (!Guid.TryParse(id, out var patientId))
            return ApiError.NotFound(http, "patient was not found");

        var facilityId = await repo.FindPatientFacility(patientId, ct);
        if (facilityId is null)
            return ApiError.NotFound(http, "patient was not found");

        if (!Access.CanWrite(http.User, facilityId))
            return ApiError.Forbidden(http, "You can only record contacts for your own facility's patients");

        var result = await repo.AddContactAttempt(idempotencyKey ?? Guid.NewGuid(), patientId,
            body!.ContactedAt!.Value, body.Note, http.User.Identity!.Name!, ct);

        return result == ContactResult.Conflict
            ? ApiError.Create(http, StatusCodes.Status409Conflict, "IDEMPOTENCY_KEY_REUSED",
                $"This {IdempotencyHeader} was already used for a different contact attempt")
            : Results.NoContent();   // Created or Replayed: the caller sees the same answer
    }
}
