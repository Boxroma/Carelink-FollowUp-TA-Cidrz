using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareLink.FollowUp.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "facility",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    district = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facility", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "patient",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    facility_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    patient_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    sex = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_patient", x => x.id);
                    table.CheckConstraint("ck_patient_sex", "sex IN ('female', 'male', 'other')");
                    table.ForeignKey(
                        name: "fk_patient_facility_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facility",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_attempt",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contacted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    recorded_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contact_attempt", x => x.id);
                    table.ForeignKey(
                        name: "fk_contact_attempt_patient_patient_id",
                        column: x => x.patient_id,
                        principalTable: "patient",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visit_date = table.Column<DateOnly>(type: "date", nullable: false),
                    next_appointment_date = table.Column<DateOnly>(type: "date", nullable: true),
                    visit_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visit", x => x.id);
                    table.CheckConstraint("ck_visit_date_not_future", "visit_date <= (now() AT TIME ZONE 'Africa/Lusaka')::date");
                    table.CheckConstraint("ck_visit_next_appointment_not_before_visit", "next_appointment_date IS NULL OR next_appointment_date >= visit_date");
                    table.CheckConstraint("ck_visit_type", "visit_type IN ('routine', 'follow_up', 'unscheduled')");
                    table.ForeignKey(
                        name: "fk_visit_patient_patient_id",
                        column: x => x.patient_id,
                        principalTable: "patient",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contact_attempt_patient_id_contacted_at",
                table: "contact_attempt",
                columns: new[] { "patient_id", "contacted_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_patient_facility_id_patient_number",
                table: "patient",
                columns: new[] { "facility_id", "patient_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visit_patient_id_visit_date_created_at_id",
                table: "visit",
                columns: new[] { "patient_id", "visit_date", "created_at", "id" },
                descending: new[] { false, true, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contact_attempt");

            migrationBuilder.DropTable(
                name: "visit");

            migrationBuilder.DropTable(
                name: "patient");

            migrationBuilder.DropTable(
                name: "facility");
        }
    }
}
