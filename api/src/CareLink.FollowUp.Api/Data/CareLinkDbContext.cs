using Microsoft.EntityFrameworkCore;

namespace CareLink.FollowUp.Api.Data;

public class CareLinkDbContext(DbContextOptions<CareLinkDbContext> options) : DbContext(options)
{
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<ContactAttempt> ContactAttempts => Set<ContactAttempt>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Facility>(e =>
        {
            e.ToTable("facility");
            e.Property(f => f.Id).HasMaxLength(20);
            e.Property(f => f.Name).HasMaxLength(200);
            e.Property(f => f.District).HasMaxLength(100);
        });

        model.Entity<Patient>(e =>
        {
            e.ToTable("patient", t =>
                t.HasCheckConstraint("ck_patient_sex", "sex IN ('female', 'male', 'other')"));
            e.Property(p => p.FacilityId).HasMaxLength(20);
            e.Property(p => p.PatientNumber).HasMaxLength(30);
            e.Property(p => p.FirstName).HasMaxLength(100);
            e.Property(p => p.LastName).HasMaxLength(100);
            e.Property(p => p.Sex).HasMaxLength(10);
            e.Property(p => p.PhoneNumber).HasMaxLength(20);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("now()");

            // Patient numbers are unique within a facility. This index also
            // serves "all patients in facility X", the first step of the follow-up query.
            e.HasIndex(p => new { p.FacilityId, p.PatientNumber }).IsUnique();
            e.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Visit>(e =>
        {
            e.ToTable("visit", t =>
            {
                t.HasCheckConstraint("ck_visit_type", "visit_type IN ('routine', 'follow_up', 'unscheduled')");
                t.HasCheckConstraint("ck_visit_next_appointment_not_before_visit",
                    "next_appointment_date IS NULL OR next_appointment_date >= visit_date");
                // "Not in the future" is judged in CAT. Postgres checks this only on
                // insert/update; a row that passed stays valid as time moves on.
                t.HasCheckConstraint("ck_visit_date_not_future",
                    "visit_date <= (now() AT TIME ZONE 'Africa/Lusaka')::date");
            });
            e.Property(v => v.VisitType).HasMaxLength(20);
            e.Property(v => v.CreatedAt).HasDefaultValueSql("now()");

            // Finds a patient's latest visit as of R in one index lookup:
            // newest visit_date first, ties broken by most recently recorded.
            e.HasIndex(v => new { v.PatientId, v.VisitDate, v.CreatedAt, v.Id })
                .IsDescending(false, true, true, true);
            // Clinical records are never removed by cascading from a patient delete.
            e.HasOne(v => v.Patient).WithMany().HasForeignKey(v => v.PatientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<ContactAttempt>(e =>
        {
            e.ToTable("contact_attempt");
            e.Property(c => c.Note).HasMaxLength(1000);
            e.Property(c => c.RecordedBy).HasMaxLength(100);
            e.Property(c => c.CreatedAt).HasDefaultValueSql("now()");

            // Serves "last contact attempt" for each patient on the list.
            e.HasIndex(c => new { c.PatientId, c.ContactedAt }).IsDescending(false, true);
            e.HasOne(c => c.Patient).WithMany().HasForeignKey(c => c.PatientId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
