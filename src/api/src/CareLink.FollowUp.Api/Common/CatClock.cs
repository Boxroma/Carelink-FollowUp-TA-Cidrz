namespace CareLink.FollowUp.Api.Common;

// "Today" as a calendar date in Central Africa Time. Code asks this instead of
// reading DateTime.Now, and tests replace the TimeProvider to fix the date.
public class CatClock(TimeProvider time)
{
    private static readonly TimeZoneInfo Cat = TimeZoneInfo.FindSystemTimeZoneById("Africa/Lusaka");

    public DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Cat).DateTime);
}
