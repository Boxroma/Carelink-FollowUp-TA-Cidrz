using System.Net;
using System.Net.Http.Json;
using CareLink.FollowUp.Api.Common;

namespace CareLink.FollowUp.Api.Tests;

// Who may read the follow-up list, and the correlation id on responses.
[Collection(nameof(ApiCollection))]
public class AuthTests(ApiFixture fixture)
{
    private async Task<HttpResponseMessage> GetList(string facilityId, string? token)
    {
        var t = await new TestData(fixture, facilityId).WithFacility();
        return await t.Client(token).GetAsync($"/api/follow-up?facility_id={facilityId}");
    }

    [Fact]
    public async Task No_token_returns_401_with_the_error_shape()
    {
        var response = await GetList(ApiFixture.ClinicFacilityA, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json);
        Assert.Equal("UNAUTHORIZED", body!.Error.Code);
    }

    [Fact]
    public async Task Unknown_token_returns_401()
    {
        var response = await GetList(ApiFixture.ClinicFacilityA, token: "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Clinician_can_read_own_facility()
    {
        var response = await GetList(ApiFixture.ClinicFacilityA, ApiFixture.ClinicianAToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Clinician_cannot_read_another_facility()
    {
        var response = await GetList(ApiFixture.ClinicFacilityB, ApiFixture.ClinicianAToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json);
        Assert.Equal("FORBIDDEN", body!.Error.Code);
    }

    [Fact]
    public async Task District_officer_can_read_any_facility()
    {
        Assert.Equal(HttpStatusCode.OK, (await GetList(ApiFixture.ClinicFacilityA, ApiFixture.DistrictToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetList(ApiFixture.ClinicFacilityB, ApiFixture.DistrictToken)).StatusCode);
    }

    [Fact]
    public async Task Caller_correlation_id_is_echoed_in_header_and_error_body()
    {
        var client = new TestData(fixture).Client();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "abc-123");

        var response = await client.GetAsync("/api/follow-up");   // missing facility_id -> 400

        Assert.Equal("abc-123", response.Headers.GetValues("X-Correlation-Id").Single());
        var body = await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json);
        Assert.Equal("abc-123", body!.Error.CorrelationId);
    }

    [Fact]
    public async Task Unsafe_correlation_id_is_replaced()
    {
        var client = new TestData(fixture).Client();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "<script>");

        var response = await client.GetAsync("/health");

        var id = response.Headers.GetValues("X-Correlation-Id").Single();
        Assert.NotEqual("<script>", id);
        Assert.Matches("^[a-f0-9]{12}$", id);
    }
}
