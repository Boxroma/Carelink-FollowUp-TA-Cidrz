namespace CareLink.FollowUp.Api.Tests;

// The follow-up rule: worked examples, status boundaries and the open edge cases.
// All tests run against the real SQL in a real Postgres. R = 2026-10-06 unless stated.
[Collection(nameof(ApiCollection))]
public class FollowUpRuleTests(ApiFixture fixture)
{
    private Task<TestData> NewFacility() => new TestData(fixture).WithFacility();

    [Fact]
    public async Task Worked_examples_from_section_15_5()
    {
        var t = await NewFacility();
        var thandiwe = await t.AddPatient("0101-000471");
        await t.AddVisit(thandiwe, "2026-07-02", "2026-08-02");
        await t.AddVisit(thandiwe, "2026-08-05", "2026-09-05");
        await t.AddVisit(await t.AddPatient("0101-000472"), "2026-08-20", "2026-09-10");
        await t.AddVisit(await t.AddPatient("0101-000473"), "2026-08-28", "2026-09-28");
        await t.AddVisit(await t.AddPatient("0101-000474"), "2026-09-01", "2026-09-29");
        await t.AddVisit(await t.AddPatient("0101-000476"), "2026-09-15", "2026-10-06");
        // Chipo is at another facility in the pack; here she shares the test facility.
        await t.AddVisit(await t.AddPatient("0207-000018"), "2026-09-28", null);

        var page = await t.GetFollowUp("&reference_date=2026-10-06&overdue_days=7&sort=days_overdue_desc");

        var actual = page.Items.Select(i => (i.PatientNumber, i.DaysOverdue, i.FollowUpStatus));
        Assert.Equal(
        [
            ("0101-000471", 31, "overdue"),   // only her latest visit's appointment counts
            ("0101-000472", 26, "overdue"),
            ("0101-000473", 8, "overdue"),
            ("0101-000474", 7, "missed"),     // exactly n days: missed, not overdue
            ("0101-000476", 0, "due_soon"),
        ], actual);
        Assert.Equal(5, page.Total);          // Chipo: latest visit set no appointment
    }

    [Theory]
    [InlineData(-8, null)]          // more than 7 days ahead: not listed
    [InlineData(-7, "due_soon")]
    [InlineData(0, "due_soon")]     // appointment is today
    [InlineData(1, "missed")]
    [InlineData(7, "missed")]       // = n
    [InlineData(8, "overdue")]      // n + 1
    [InlineData(400, "overdue")]
    public async Task Status_boundaries_with_default_overdue_days(int daysOverdue, string? expectedStatus)
    {
        var t = await NewFacility();
        await t.AddPatientWithDaysOverdue(daysOverdue);

        var page = await t.GetFollowUp();

        if (expectedStatus is null)
        {
            Assert.Empty(page.Items);
            return;
        }
        var item = Assert.Single(page.Items);
        Assert.Equal(daysOverdue, item.DaysOverdue);
        Assert.Equal(expectedStatus, item.FollowUpStatus);
    }

    [Theory]
    [InlineData(3, 3, "missed")]
    [InlineData(3, 4, "overdue")]
    [InlineData(0, 1, "overdue")]   // n = 0: nothing is "missed", any past appointment is overdue
    [InlineData(30, 30, "missed")]
    [InlineData(30, 31, "overdue")]
    public async Task Overdue_days_parameter_moves_the_missed_overdue_boundary(int n, int daysOverdue, string expected)
    {
        var t = await NewFacility();
        await t.AddPatientWithDaysOverdue(daysOverdue);

        var page = await t.GetFollowUp($"&overdue_days={n}");

        Assert.Equal(expected, Assert.Single(page.Items).FollowUpStatus);
    }

    [Fact]
    public async Task Latest_visit_without_appointment_takes_patient_off_the_list()
    {
        var t = await NewFacility();
        var p = await t.AddPatient();
        await t.AddVisit(p, "2026-08-01", "2026-09-01");   // would be overdue on its own
        await t.AddVisit(p, "2026-09-20", null);

        Assert.Empty((await t.GetFollowUp()).Items);
    }

    [Fact]
    public async Task Two_visits_on_the_same_date_the_most_recently_recorded_wins()
    {
        var t = await NewFacility();
        var p = await t.AddPatient();
        var morning = new DateTimeOffset(2026, 9, 20, 8, 0, 0, TimeSpan.Zero);
        await t.AddVisit(p, "2026-09-20", "2026-09-25", createdAt: morning.AddHours(4));  // recorded later
        await t.AddVisit(p, "2026-09-20", "2026-10-30", createdAt: morning);

        var item = Assert.Single((await t.GetFollowUp()).Items);
        Assert.Equal(TestData.D("2026-09-25"), item.AppointmentDate);
        Assert.Equal("overdue", item.FollowUpStatus);
    }

    [Fact]
    public async Task Visits_after_the_reference_date_are_ignored()
    {
        var t = await NewFacility();
        var p = await t.AddPatient();
        await t.AddVisit(p, "2026-09-01", "2026-09-20");   // as of R: 16 days overdue
        await t.AddVisit(p, "2026-10-10", null);           // after R: ignored

        var item = Assert.Single((await t.GetFollowUp("&reference_date=2026-10-06")).Items);
        Assert.Equal(16, item.DaysOverdue);
    }

    [Fact]
    public async Task Next_appointment_on_the_visit_date_is_a_normal_appointment()
    {
        var t = await NewFacility();
        var p = await t.AddPatient();
        await t.AddVisit(p, "2026-10-05", "2026-10-05");

        var item = Assert.Single((await t.GetFollowUp()).Items);
        Assert.Equal(1, item.DaysOverdue);
        Assert.Equal("missed", item.FollowUpStatus);
    }

    [Fact]
    public async Task Reference_date_defaults_to_today_in_CAT()
    {
        var t = await NewFacility();
        await t.AddPatientWithDaysOverdue(0);   // appointment on the fixture's "today"

        var item = Assert.Single((await t.GetFollowUp()).Items);
        Assert.Equal(0, item.DaysOverdue);
    }
}
