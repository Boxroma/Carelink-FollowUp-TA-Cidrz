namespace CareLink.FollowUp.Api.Data;

// Plain entity classes. Allowed values for Sex and VisitType are enforced
// by check constraints in CareLinkDbContext, so bad data can't get in by any path.

public class Facility
{
    public required string Id { get; set; }          // e.g. "FAC-0101"
    public required string Name { get; set; }
    public required string District { get; set; }
}

public class Patient
{
    public Guid Id { get; set; }
    public required string FacilityId { get; set; }
    public required string PatientNumber { get; set; }  // unique within a facility
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public required string Sex { get; set; }            // female | male | other
    public string? PhoneNumber { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Facility? Facility { get; set; }
}

public class Visit
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public DateOnly VisitDate { get; set; }
    public DateOnly? NextAppointmentDate { get; set; }
    public required string VisitType { get; set; }      // routine | follow_up | unscheduled
    public DateTimeOffset CreatedAt { get; set; }

    public Patient? Patient { get; set; }
}

public class ContactAttempt
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public DateTimeOffset ContactedAt { get; set; }
    public string? Note { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Patient? Patient { get; set; }
}
