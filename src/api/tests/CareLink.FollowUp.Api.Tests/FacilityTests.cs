using System.Net;
using System.Net.Http.Json;
using CareLink.FollowUp.Api.Facilities;

namespace CareLink.FollowUp.Api.Tests;

// GET /api/facilities returns only the facilities the caller may read.
[Collection(nameof(ApiCollection))]
public class FacilityTests(ApiFixture fixture)
{
    private async Task<List<FacilityItem>> GetFacilities(string token)
    {
        // Make sure both clinician facilities exist before listing.
        await new TestData(fixture, ApiFixture.ClinicFacilityA).WithFacility();
        await new TestData(fixture, ApiFixture.ClinicFacilityB).WithFacility();

        var response = await new TestData(fixture).Client(token).GetAsync("/api/facilities");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<FacilityItem>>(TestData.Json))!;
    }

    [Fact]
    public async Task Clinician_sees_only_own_facility()
    {
        var facilities = await GetFacilities(ApiFixture.ClinicianAToken);

        Assert.Equal(ApiFixture.ClinicFacilityA, Assert.Single(facilities).FacilityId);
    }

    [Fact]
    public async Task District_officer_sees_all_facilities()
    {
        var ids = (await GetFacilities(ApiFixture.DistrictToken)).Select(f => f.FacilityId).ToList();

        Assert.Contains(ApiFixture.ClinicFacilityA, ids);
        Assert.Contains(ApiFixture.ClinicFacilityB, ids);
    }

    [Fact]
    public async Task No_token_gets_401()
    {
        var response = await new TestData(fixture).Client(token: null).GetAsync("/api/facilities");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
