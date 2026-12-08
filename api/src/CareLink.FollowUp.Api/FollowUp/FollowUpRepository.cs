using CareLink.FollowUp.Api.Data;
using Microsoft.EntityFrameworkCore;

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

public class FollowUpRepository(CareLinkDbContext db)
{
    public Task<bool> FacilityExists(string facilityId, CancellationToken ct) =>
        db.Facilities.AnyAsync(f => f.Id == facilityId, ct);

    public Task<string?> FindPatientFacility(Guid patientId, CancellationToken ct) =>
        db.Patients.Where(p => p.Id == patientId).Select(p => p.FacilityId).FirstOrDefaultAsync(ct);

    public async Task AddContactAttempt(Guid patientId, DateTimeOffset contactedAt, string? note,
        string recordedBy, CancellationToken ct)
    {
        db.ContactAttempts.Add(new ContactAttempt
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            ContactedAt = contactedAt.ToUniversalTime(),   // Npgsql stores timestamptz as UTC
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            RecordedBy = recordedBy,
        });
        await db.SaveChangesAsync(ct);
    }

    // The whole follow-up rule runs in the database. Read top to bottom:
    //   latest     - each patient's latest visit on or before R (ties: most recently recorded)
    //                that set a next appointment; days_overdue = R - appointment date.
    //   classified - status from days_overdue; NULL means "not listed" (more than 7 days ahead).
    //   page       - filter by status, count the total, sort, take one page.
    //   final      - add the last contact attempt for just the rows on this page.
    public async Task<List<FollowUpRow>> GetPage(FollowUpQuery q, CancellationToken ct)
    {
        var limit = q.PageSize;
        var offset = (long)(q.Page - 1) * q.PageSize;
        // ORDER BY direction can't be a SQL parameter, so it is chosen from two fixed
        // strings here; no user input is ever placed in the SQL text.
        var direction = q.SortDescending ? "DESC" : "ASC";

        var sql = $"""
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
            page AS (
                SELECT *, COUNT(*) OVER () AS total
                FROM classified
                WHERE follow_up_status = ANY(@statuses)
                ORDER BY days_overdue {direction}, patient_number
                LIMIT @limit OFFSET @offset
            )
            SELECT page.*,
                   (SELECT max(c.contacted_at) FROM contact_attempt c WHERE c.patient_id = page.id)
                       AS last_contact_attempt
            FROM page
            ORDER BY days_overdue {direction}, patient_number
            """;

        return await db.Database
            .SqlQueryRaw<FollowUpRow>(sql,
                new Npgsql.NpgsqlParameter("reference_date", q.ReferenceDate),
                new Npgsql.NpgsqlParameter("facility_id", q.FacilityId),
                new Npgsql.NpgsqlParameter("overdue_days", q.OverdueDays),
                new Npgsql.NpgsqlParameter("statuses", q.Statuses),
                new Npgsql.NpgsqlParameter("limit", limit),
                new Npgsql.NpgsqlParameter("offset", offset))
            .ToListAsync(ct);
    }
}
