using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProhvatApp.Infrastructure.Persistence;

#nullable disable

namespace ProhvatApp.Infrastructure.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20270101120000_AddCheckInAndHomePrivacyZone")]
    public partial class AddCheckInAndHomePrivacyZone : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CheckInStatus",
                table: "RideMembers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckedInAt",
                table: "RideMembers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "HomePrivacyLat",
                table: "Users",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "HomePrivacyLng",
                table: "Users",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HomePrivacyRadiusMeters",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckInStatus",
                table: "RideMembers");

            migrationBuilder.DropColumn(
                name: "CheckedInAt",
                table: "RideMembers");

            migrationBuilder.DropColumn(
                name: "HomePrivacyLat",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "HomePrivacyLng",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "HomePrivacyRadiusMeters",
                table: "Users");
        }
    }
}
