using System;
using BeautySalon.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BeautySalon.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClientPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "customer_id",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "booked_online",
                table: "appointments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "online_booking_policy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    max_days_ahead = table.Column<int>(type: "integer", nullable: false),
                    min_notice_minutes = table.Column<int>(type: "integer", nullable: false),
                    cancellation_hours = table.Column<int>(type: "integer", nullable: false),
                    requires_approval = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_online_booking_policy", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_asp_net_users_customer_id",
                table: "AspNetUsers",
                column: "customer_id",
                unique: true,
                filter: "customer_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_asp_net_users_customers_customer_id",
                table: "AspNetUsers",
                column: "customer_id",
                principalTable: "customers",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Online requests (status Requested) hold their slot too, so the no-overlap guarantees must include them.
            migrationBuilder.Sql(OverlapConstraints("'Booked', 'CheckedIn', 'Completed', 'Requested'"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(OverlapConstraints("'Booked', 'CheckedIn', 'Completed'"));

            migrationBuilder.DropForeignKey(
                name: "fk_asp_net_users_customers_customer_id",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "online_booking_policy");

            migrationBuilder.DropIndex(
                name: "ix_asp_net_users_customer_id",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "customer_id",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "booked_online",
                table: "appointments");
        }

        private static string OverlapConstraints(string statuses) => $"""
            ALTER TABLE appointments DROP CONSTRAINT IF EXISTS {AppointmentConstraints.StaffNoOverlap};
            ALTER TABLE appointments DROP CONSTRAINT IF EXISTS {AppointmentConstraints.CustomerNoOverlap};
            ALTER TABLE appointments ADD CONSTRAINT {AppointmentConstraints.StaffNoOverlap}
                EXCLUDE USING gist (staff_member_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
                WHERE (status IN ({statuses}));
            ALTER TABLE appointments ADD CONSTRAINT {AppointmentConstraints.CustomerNoOverlap}
                EXCLUDE USING gist (customer_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
                WHERE (status IN ({statuses}));
            """;
    }
}
