using CareLink.FollowUp.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CareLink.FollowUp.Api.FollowUp;

// One row of the follow-up SQL result. Total repeats on every row (COUNT(*) OVER ()).
public record FollowUpRow(
    Guid Id,
    string PatientNumber,
    string FirstName,
    string LastName,
    string FacilityId,
    string FacilityName,
    string? PhoneNumber,
    DateOnly AppointmentDate,
    int DaysOverdue,
    string FollowUpStatus,
    DateTimeOffset? LastContactAttempt,
    long Total);

public enum ContactResult { Created, Replayed, Conflict }

public class FollowUpRepository(CareLinkDbContext db)
{
    public Task<bool> FacilityExists(string facilityId, CancellationToken ct) =>
        db.Facilities.AnyAsync(f => f.Id == facilityId, ct);

    public Task<string?> FindPatientFacility(Guid patientId, CancellationToken ct) =>
        db.Patients.Where(p => p.Id == patientId).Select(p => p.FacilityId).FirstOrDefaultAsync(ct);

    // Inserts the contact attempt with the given id. The id is the client's
    // Idempotency-Key when it sent one, so replaying the same request finds the
    // existing row instead of creating a duplicate:
    //   - same id, same content      -> Replayed (the caller answers 204 as before)
    //   - same id, different content -> Conflict (409: the key was reused for something else)
    public async Task<ContactResult> AddContactAttempt(Guid id, Guid patientId, DateTimeOffset contactedAt,
        string? note, string recordedBy, CancellationToken ct)
    {
        var attempt = new ContactAttempt
        {
            Id = id,
            PatientId = patientId,
            // Postgres keeps microseconds; trim to that so a replay compares equal.
            ContactedAt = new DateTimeOffset(contactedAt.UtcTicks - contactedAt.UtcTicks % 10, TimeSpan.Zero),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            RecordedBy = recordedBy,
        };

        // Normal replay path: the row is already there.
        var existing = await db.ContactAttempts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (existing is not null)
            return SameContent(existing, attempt) ? ContactResult.Replayed : ContactResult.Conflict;

        try
        {
            db.ContactAttempts.Add(attempt);
            await db.SaveChangesAsync(ct);
            return ContactResult.Created;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Rare: two replays arrived together and the other one inserted first.
            db.ChangeTracker.Clear();
            existing = await db.ContactAttempts.AsNoTracking().FirstAsync(c => c.Id == id, ct);
            return SameContent(existing, attempt) ? ContactResult.Replayed : ContactResult.Conflict;
        }
    }

    private static bool SameContent(ContactAttempt a, ContactAttempt b) =>
        a.PatientId == b.PatientId
        && a.ContactedAt == b.ContactedAt
        && a.Note == b.Note
        && a.RecordedBy == b.RecordedBy;

    // The whole follow-up rule runs in the database. Read top to bottom:
    //   latest     - each patient's latest visit on or before R (ties: most recently recorded)
    //                that set a next appointment; days_overdue = R - appointment date.
    //   classified - status from days_overdue; NULL means "not listed" (more than 7 days ahead).
    //   filtered   - keep the requested statuses.
    // GetPage then counts, sorts and takes one page, adding the last contact attempt
    // for just the rows on that page.
    private const string FilteredSql = """
        WITH latest AS (
            SELECT p.id, p.patient_number, p.first_name, p.last_name, p.facility_id,
                   f.name AS facility_name, p.phone_number,
                   lv.next_appointment_date AS appointment_date,
                   (@reference_date - lv.next_appointment_date) AS days_overdue
            FROM patient p
            JOIN facility f ON f.id = p.facility_id
            CROSS JOIN LATERAL (
                SELECT v.next_appointment_date
                FROM visit v
                WHERE v.patient_id = p.id
                  AND v.visit_date <= @reference_date
                ORDER BY v.visit_date DESC, v.created_at DESC, v.id DESC
                LIMIT 1
            ) lv
            WHERE p.facility_id = @facility_id
              AND lv.next_appointment_date IS NOT NULL
        ),
        classified AS (
            SELECT *,
                   CASE
                       WHEN days_overdue > @overdue_days THEN 'overdue'
                       WHEN days_overdue >= 1            THEN 'missed'
                       WHEN days_overdue >= -7           THEN 'due_soon'
                   END AS follow_up_status
            FROM latest
        ),
        filtered AS (
            SELECT * FROM classified WHERE follow_up_status = ANY(@statuses)
        )
        """;

    public async Task<(List<FollowUpRow> Rows, long Total)> GetPage(FollowUpQuery q, CancellationToken ct)
    {
        // ORDER BY direction can't be a SQL parameter, so it is chosen from two fixed
        // strings here; no user input is ever placed in the SQL text.
        var direction = q.SortDescending ? "DESC" : "ASC";

        var pageSql = FilteredSql + $"""
            , page AS (
                SELECT *, COUNT(*) OVER () AS total
                FROM filtered
                ORDER BY days_overdue {direction}, patient_number
                LIMIT @limit OFFSET @offset
            )
            SELECT page.*,
                   (SELECT max(c.contacted_at) FROM contact_attempt c WHERE c.patient_id = page.id)
                       AS last_contact_attempt
            FROM page
            ORDER BY days_overdue {direction}, patient_number
            """;

        var rows = await db.Database
            .SqlQueryRaw<FollowUpRow>(pageSql, [
                ..Parameters(q),
                new NpgsqlParameter("limit", q.PageSize),
                new NpgsqlParameter("offset", (long)(q.Page - 1) * q.PageSize)])
            .ToListAsync(ct);

        if (rows.Count > 0 || q.Page == 1)
            return (rows, rows.Count > 0 ? rows[0].Total : 0);

        // A page past the end has no rows to carry the window count, so count
        // separately. Rare (a client asking beyond the last page), so it costs
        // nothing on the normal path.
        var total = await db.Database
            .SqlQueryRaw<long>(FilteredSql + """SELECT count(*) AS "Value" FROM filtered""", Parameters(q))
            .SingleAsync(ct);
        return (rows, total);
    }

    // New parameter objects on each call: Npgsql won't share one between commands.
    private static NpgsqlParameter[] Parameters(FollowUpQuery q) =>
    [
        new("reference_date", q.ReferenceDate),
        new("facility_id", q.FacilityId),
        new("overdue_days", q.OverdueDays),
        new("statuses", q.Statuses),
    ];
}
