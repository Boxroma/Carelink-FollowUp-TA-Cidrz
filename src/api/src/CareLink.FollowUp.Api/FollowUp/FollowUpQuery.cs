using System.Globalization;
using Microsoft.Extensions.Primitives;

namespace CareLink.FollowUp.Api.FollowUp;

public static class FollowUpStatus
{
    public const string DueSoon = "due_soon";
    public const string Missed = "missed";
    public const string Overdue = "overdue";

    public static readonly string[] All = [DueSoon, Missed, Overdue];
}

// A validated GET /api/follow-up request.
public record FollowUpQuery(
    string FacilityId,
    string[] Statuses,
    int OverdueDays,
    DateOnly ReferenceDate,
    bool SortDescending,
    int Page,
    int PageSize)
{
    public const int MaxPageSize = 200;
    public const int MaxOverdueDays = 365;

    // Parses the raw query string. Returns the query, or the list of problems.
    // Parsing by hand (rather than minimal-API binding) lets every bad value
    // produce our own error shape with a clear message.
    public static (FollowUpQuery? Query, List<string> Errors) Parse(IQueryCollection q, DateOnly today)
    {
        var errors = new List<string>();

        var facilityId = q["facility_id"].ToString().Trim();
        if (facilityId.Length == 0)
            errors.Add("facility_id is required");

        // status may be repeated (?status=a&status=b) or comma-separated (?status=a,b).
        var statuses = SplitValues(q["status"]);
        if (statuses.Length == 0)
            statuses = FollowUpStatus.All;
        foreach (var s in statuses.Where(s => !FollowUpStatus.All.Contains(s)))
            errors.Add($"status '{s}' is not one of due_soon, missed, overdue");

        var overdueDays = ParseInt(q, "overdue_days", 7, 0, MaxOverdueDays, errors);
        var page = ParseInt(q, "page", 1, 1, int.MaxValue, errors);
        var pageSize = ParseInt(q, "page_size", 50, 1, MaxPageSize, errors);

        var referenceDate = today;
        var rawDate = q["reference_date"].ToString();
        if (rawDate.Length > 0 && !DateOnly.TryParseExact(
                rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out referenceDate))
            errors.Add("reference_date must be a date in the form YYYY-MM-DD");

        var sort = q["sort"].ToString();
        if (sort.Length > 0 && sort is not ("days_overdue_desc" or "days_overdue_asc"))
            errors.Add("sort must be days_overdue_desc or days_overdue_asc");

        if (errors.Count > 0)
            return (null, errors);

        return (new FollowUpQuery(
            facilityId,
            statuses.Distinct().ToArray(),
            overdueDays,
            referenceDate,
            SortDescending: sort != "days_overdue_asc",   // default: most overdue first
            page,
            pageSize), errors);
    }

    private static string[] SplitValues(StringValues values) =>
        values.SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
              .ToArray();

    private static int ParseInt(IQueryCollection q, string name, int defaultValue, int min, int max, List<string> errors)
    {
        var raw = q[name].ToString();
        if (raw.Length == 0)
            return defaultValue;
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max)
            return value;
        errors.Add(max == int.MaxValue
            ? $"{name} must be a whole number of at least {min}"
            : $"{name} must be a whole number from {min} to {max}");
        return defaultValue;
    }
}
