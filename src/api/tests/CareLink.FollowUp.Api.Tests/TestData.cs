using System.Net.Http.Json;
using System.Text.Json;
using CareLink.FollowUp.Api.Data;
using CareLink.FollowUp.Api.FollowUp;
using Microsoft.Extensions.DependencyInjection;

namespace CareLink.FollowUp.Api.Tests;

// Small helpers to insert rows and call the API. By default each instance owns
// a fresh facility with a unique id, which keeps tests independent.
public class TestData(ApiFixture fixture, string? facilityId = null)
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public string FacilityId { get; } = facilityId ?? "T-" + Guid.NewGuid().ToString("N")[..8];

    private int _nextPatientNumber = 1;

    public static DateOnly D(string isoDate) => DateOnly.Parse(isoDate);

    // Creates the facility unless it already exists (the fixed clinician facilities are shared).
    public async Task<TestData> WithFacility()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CareLinkDbContext>();
        if (await db.Facilities.FindAsync(FacilityId) is null)
        {
            db.Facilities.Add(new Facility { Id = FacilityId, Name = "Test Clinic", District = "Test" });
            await db.SaveChangesAsync();
        }
        return this;
    }

    public async Task<Patient> AddPatient(string? patientNumber = null)
    {
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            FacilityId = FacilityId,
            PatientNumber = patientNumber ?? $"P-{_nextPatientNumber++:D4}",
            FirstName = "Test",
            LastName = "Patient",
            DateOfBirth = D("1990-01-01"),
            Sex = "female",
        };
        await Save(db => db.Patients.Add(patient));
        return patient;
    }

    public Task AddVisit(Patient p, string visitDate, string? nextAppointment, DateTimeOffset? createdAt = null) =>
        Save(db => db.Visits.Add(new Visit
        {
            Id = Guid.NewGuid(),
            PatientId = p.Id,
            VisitDate = D(visitDate),
            NextAppointmentDate = nextAppointment is null ? null : D(nextAppointment),
            VisitType = "routine",
            // Default: a fixed time on the visit day, so tie-break tests can set later times.
            CreatedAt = createdAt ?? new DateTimeOffset(D(visitDate), new TimeOnly(9, 0), TimeSpan.Zero),
        }));

    // A patient with a single visit whose next appointment is daysOverdue days before R.
    public async Task<Patient> AddPatientWithDaysOverdue(int daysOverdue, string? patientNumber = null)
    {
        var r = DateOnly.FromDateTime(ApiFixture.Now.DateTime);
        var appointment = r.AddDays(-daysOverdue);
        var visitDate = appointment < r ? appointment.AddDays(-30) : r.AddDays(-1);
        var patient = await AddPatient(patientNumber);
        await AddVisit(patient, visitDate.ToString("yyyy-MM-dd"), appointment.ToString("yyyy-MM-dd"));
        return patient;
    }

    // An API client sending the given bearer token (null: no Authorization header).
    public HttpClient Client(string? token = ApiFixture.DistrictToken)
    {
        var client = fixture.Factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    // GET /api/follow-up for this facility. extraQuery is appended as-is, e.g. "&status=missed".
    public async Task<FollowUpPage> GetFollowUp(string extraQuery = "")
    {
        var response = await Client().GetAsync($"/api/follow-up?facility_id={FacilityId}{extraQuery}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FollowUpPage>(Json))!;
    }

    private async Task Save(Action<CareLinkDbContext> change)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CareLinkDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }
}
