using CareLink.FollowUp.Api.Auth;
using CareLink.FollowUp.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CareLink.FollowUp.Api.Facilities;

// JSON: { "facility_id": "FAC-0101", "name": "...", "district": "..." }
public record FacilityItem(string FacilityId, string Name, string District);

public static class FacilityEndpoints
{
    public static void MapFacilityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/facilities", GetFacilities)
            .RequireAuthorization(p => p.RequireRole(Roles.Clinician, Roles.DistrictOfficer));
    }

    // Lists the facilities the caller may read, for the screen's facility dropdown.
    // The same rule as the follow-up list: a clinician sees only their own
    // facility, a district officer sees all of them.
    private static async Task<List<FacilityItem>> GetFacilities(
        HttpContext http, CareLinkDbContext db, CancellationToken ct)
    {
        var query = db.Facilities.AsNoTracking();

        if (!http.User.IsInRole(Roles.DistrictOfficer))
        {
            var ownFacility = Access.FacilityOf(http.User);
            query = query.Where(f => f.Id == ownFacility);
        }

        return await query
            .OrderBy(f => f.Name)
            .Select(f => new FacilityItem(f.Id, f.Name, f.District))
            .ToListAsync(ct);
    }
}
