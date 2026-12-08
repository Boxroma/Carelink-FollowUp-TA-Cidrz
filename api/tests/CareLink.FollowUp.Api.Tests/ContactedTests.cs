using System.Net;
using System.Net.Http.Json;
using CareLink.FollowUp.Api.Common;
using CareLink.FollowUp.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CareLink.FollowUp.Api.Tests;

// POST /api/follow-up/{id}/contacted
[Collection(nameof(ApiCollection))]
public class ContactedTests(ApiFixture fixture)
{
    private static readonly object ValidBody = new { contacted_at = "2026-10-06T07:30:00Z", note = "Phoned, will come Friday" };

    private async Task<Data.Patient> PatientAtClinicA()
    {
        var t = await new TestData(fixture, ApiFixture.ClinicFacilityA).WithFacility();
        return await t.AddPatientWithDaysOverdue(10, $"C-{Guid.NewGuid():N}"[..12]);
    }

    private HttpClient Client(string? token) => new TestData(fixture).Client(token);

    private static Task<HttpResponseMessage> Post(HttpClient client, object patientId, object? body) =>
        client.PostAsJsonAsync($"/api/follow-up/{patientId}/contacted", body);

    private async Task<string> ErrorMessage(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json))!.Error.Message;

    [Fact]
    public async Task Clinician_records_a_contact_for_own_facility()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(ApiFixture.ClinicianAToken), patient.Id, ValidBody);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = fixture.Factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<CareLinkDbContext>()
            .ContactAttempts.SingleAsync(c => c.PatientId == patient.Id);
        Assert.Equal(new DateTimeOffset(2026, 10, 6, 7, 30, 0, TimeSpan.Zero), saved.ContactedAt);
        Assert.Equal("Phoned, will come Friday", saved.Note);
        Assert.Equal("clinician.a", saved.RecordedBy);   // taken from the token, not the body
    }

    [Fact]
    public async Task Recorded_contact_appears_as_last_contact_attempt_in_the_list()
    {
        var patient = await PatientAtClinicA();
        await Post(Client(ApiFixture.ClinicianAToken), patient.Id, ValidBody);

        var page = await new TestData(fixture, ApiFixture.ClinicFacilityA).GetFollowUp("&page_size=200");

        var item = page.Items.Single(i => i.Id == patient.Id.ToString());
        Assert.Equal(new DateTime(2026, 10, 6, 7, 30, 0, DateTimeKind.Utc), item.LastContactAttempt);
    }

    [Fact]
    public async Task District_officer_gets_403()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(ApiFixture.DistrictToken), patient.Id, ValidBody);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Clinician_from_another_facility_gets_403()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(ApiFixture.ClinicianBToken), patient.Id, ValidBody);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task No_token_gets_401()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(token: null), patient.Id, ValidBody);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("8b0c2f5e-0000-0000-0000-000000000000")]
    public async Task Unknown_patient_gets_404(string id)
    {
        var response = await Post(Client(ApiFixture.ClinicianAToken), id, ValidBody);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_contacted_at_gets_400()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(ApiFixture.ClinicianAToken), patient.Id, new { note = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("contacted_at is required", await ErrorMessage(response));
    }

    [Fact]
    public async Task Future_contacted_at_gets_400()
    {
        var patient = await PatientAtClinicA();
        var tomorrow = ApiFixture.Now.AddDays(1).ToString("O");

        var response = await Post(Client(ApiFixture.ClinicianAToken), patient.Id, new { contacted_at = tomorrow });

        Assert.Equal("contacted_at cannot be in the future", await ErrorMessage(response));
    }

    [Fact]
    public async Task Note_over_1000_characters_gets_400()
    {
        var patient = await PatientAtClinicA();

        var response = await Post(Client(ApiFixture.ClinicianAToken), patient.Id,
            new { contacted_at = "2026-10-06T07:30:00Z", note = new string('x', 1001) });

        Assert.Equal("note must be at most 1000 characters", await ErrorMessage(response));
    }

    // --- Replays (Idempotency-Key) ---

    private async Task<int> ContactCount(Guid patientId)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CareLinkDbContext>()
            .ContactAttempts.CountAsync(c => c.PatientId == patientId);
    }

    private HttpClient ClinicianAWithKey(Guid key)
    {
        var client = Client(ApiFixture.ClinicianAToken);
        client.DefaultRequestHeaders.Add("Idempotency-Key", key.ToString());
        return client;
    }

    [Fact]
    public async Task Replaying_the_same_request_with_the_same_key_records_it_once()
    {
        var patient = await PatientAtClinicA();
        var client = ClinicianAWithKey(Guid.NewGuid());

        var first = await Post(client, patient.Id, ValidBody);
        var replay = await Post(client, patient.Id, ValidBody);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        Assert.Equal(1, await ContactCount(patient.Id));
    }

    [Fact]
    public async Task Same_key_with_a_different_body_gets_409()
    {
        var patient = await PatientAtClinicA();
        var client = ClinicianAWithKey(Guid.NewGuid());
        await Post(client, patient.Id, ValidBody);

        var response = await Post(client, patient.Id, new { contacted_at = "2026-10-06T07:30:00Z", note = "Different note" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", body!.Error.Code);
        Assert.Equal(1, await ContactCount(patient.Id));
    }

    [Fact]
    public async Task Same_key_for_a_different_patient_gets_409()
    {
        var first = await PatientAtClinicA();
        var second = await PatientAtClinicA();
        var client = ClinicianAWithKey(Guid.NewGuid());
        await Post(client, first.Id, ValidBody);

        var response = await Post(client, second.Id, ValidBody);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_key_each_request_is_a_new_contact_attempt()
    {
        var patient = await PatientAtClinicA();
        var client = Client(ApiFixture.ClinicianAToken);

        await Post(client, patient.Id, ValidBody);
        await Post(client, patient.Id, ValidBody);

        Assert.Equal(2, await ContactCount(patient.Id));
    }

    [Fact]
    public async Task Key_that_is_not_a_uuid_gets_400()
    {
        var patient = await PatientAtClinicA();
        var client = Client(ApiFixture.ClinicianAToken);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "retry-1");

        var response = await Post(client, patient.Id, ValidBody);

        Assert.Equal("Idempotency-Key must be a UUID", await ErrorMessage(response));
    }

    [Fact]
    public async Task Malformed_json_gets_400_with_the_error_shape()
    {
        var patient = await PatientAtClinicA();
        var content = new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json");

        var response = await Client(ApiFixture.ClinicianAToken)
            .PostAsync($"/api/follow-up/{patient.Id}/contacted", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("Request body must be JSON", await ErrorMessage(response));
    }
}
