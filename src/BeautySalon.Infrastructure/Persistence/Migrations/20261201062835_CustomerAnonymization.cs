using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BeautySalon.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerAnonymization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_customers_contact",
                table: "customers");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "anonymized_at",
                table: "customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_contact",
                table: "customers",
                sql: "phone IS NOT NULL OR email IS NOT NULL OR anonymized_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_customers_contact",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "anonymized_at",
                table: "customers");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_contact",
                table: "customers",
                sql: "phone IS NOT NULL OR email IS NOT NULL");
        }
    }
}
