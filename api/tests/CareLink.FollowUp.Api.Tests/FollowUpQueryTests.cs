using System.Net;
using System.Net.Http.Json;
using CareLink.FollowUp.Api.Common;

namespace CareLink.FollowUp.Api.Tests;

// Filtering, sorting, paging and input validation for GET /api/follow-up.
[Collection(nameof(ApiCollection))]
public class FollowUpQueryTests(ApiFixture fixture)
{
    // One patient per status plus one not listed: due_soon (-3), missed (2), overdue (10), overdue (20).
    private async Task<TestData> FacilityWithMixedPatients()
    {
        var t = await new TestData(fixture).WithFacility();
        await t.AddPatientWithDaysOverdue(-3, "A-due");
        await t.AddPatientWithDaysOverdue(2, "B-missed");
        await t.AddPatientWithDaysOverdue(10, "C-overdue");
        await t.AddPatientWithDaysOverdue(20, "D-overdue");
        await t.AddPatientWithDaysOverdue(-30, "E-not-listed");
        return t;
    }

    [Fact]
    public async Task Filters_by_one_status()
    {
        var t = await FacilityWithMixedPatients();

        var page = await t.GetFollowUp("&status=overdue");

        Assert.All(page.Items, i => Assert.Equal("overdue", i.FollowUpStatus));
        Assert.Equal(2, page.Total);
    }

    [Theory]
    [InlineData("&status=missed,due_soon")]
    [InlineData("&status=missed&status=due_soon")]
    public async Task Filters_by_several_statuses_comma_separated_or_repeated(string query)
    {
        var t = await FacilityWithMixedPatients();

        var page = await t.GetFollowUp(query);

        Assert.Equal(["B-missed", "A-due"], page.Items.Select(i => i.PatientNumber));
    }

    [Fact]
    public async Task Only_returns_patients_of_the_requested_facility()
    {
        var mine = await FacilityWithMixedPatients();
        await FacilityWithMixedPatients();   // another facility with the same kinds of patients

        var page = await mine.GetFollowUp();

        Assert.All(page.Items, i => Assert.Equal(mine.FacilityId, i.FacilityId));
        Assert.Equal(4, page.Total);
    }

    [Theory]
    [InlineData("", new[] { 20, 10, 2, -3 })]                       // default: most overdue first
    [InlineData("&sort=days_overdue_desc", new[] { 20, 10, 2, -3 })]
    [InlineData("&sort=days_overdue_asc", new[] { -3, 2, 10, 20 })]
    public async Task Sorts_by_days_overdue(string query, int[] expected)
    {
        var t = await FacilityWithMixedPatients();

        var page = await t.GetFollowUp(query);

        Assert.Equal(expected, page.Items.Select(i => i.DaysOverdue));
    }

    [Fact]
    public async Task Pages_through_results_with_a_stable_total()
    {
        var t = await FacilityWithMixedPatients();

        var first = await t.GetFollowUp("&page=1&page_size=3");
        var second = await t.GetFollowUp("&page=2&page_size=3");

        Assert.Equal(3, first.Items.Count);
        Assert.Single(second.Items);
        Assert.Equal(4, first.Total);
        Assert.Equal(4, second.Total);
        Assert.Equal("A-due", second.Items[0].PatientNumber);
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty_but_still_reports_the_total()
    {
        var t = await FacilityWithMixedPatients();

        var page = await t.GetFollowUp("&page=5&page_size=3");

        Assert.Empty(page.Items);
        Assert.Equal(4, page.Total);
    }

    [Fact]
    public async Task Returns_the_last_contact_attempt()
    {
        var t = await new TestData(fixture).WithFacility();
        await t.AddPatientWithDaysOverdue(5);

        var item = Assert.Single((await t.GetFollowUp()).Items);

        Assert.Null(item.LastContactAttempt);   // recording contacts is covered by the POST tests
    }

    [Theory]
    [InlineData("", "facility_id is required")]
    [InlineData("?facility_id=X&status=late", "status 'late' is not one of due_soon, missed, overdue")]
    [InlineData("?facility_id=X&overdue_days=-1", "overdue_days must be a whole number from 0 to 365")]
    [InlineData("?facility_id=X&overdue_days=abc", "overdue_days must be a whole number from 0 to 365")]
    [InlineData("?facility_id=X&reference_date=06-10-2026", "reference_date must be a date in the form YYYY-MM-DD")]
    [InlineData("?facility_id=X&reference_date=2026-02-30", "reference_date must be a date in the form YYYY-MM-DD")]
    [InlineData("?facility_id=X&sort=name", "sort must be days_overdue_desc or days_overdue_asc")]
    [InlineData("?facility_id=X&page=0", "page must be a whole number of at least 1")]
    [InlineData("?facility_id=X&page_size=201", "page_size must be a whole number from 1 to 200")]
    public async Task Invalid_input_returns_400_with_the_error_shape(string query, string expectedMessage)
    {
        var response = await new TestData(fixture).Client().GetAsync("/api/follow-up" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(TestData.Json);
        Assert.Equal("VALIDATION_FAILED", body!.Error.Code);
        Assert.Equal(expectedMessage, body.Error.Message);
        Assert.False(string.IsNullOrEmpty(body.Error.CorrelationId));
    }

    [Fact]
    public async Task Unknown_facility_returns_404()
    {
        var response = await new TestData(fixture).Client().GetAsync("/api/follow-up?facility_id=FAC-NOPE");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
