using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProhvatApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeSosAndSpatialGeography : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                @"ALTER TABLE ""Users"" ALTER COLUMN ""LastKnownLocation"" TYPE geography(Point, 4326) USING ST_SetSRID(""LastKnownLocation"", 4326)::geography(Point, 4326);");

            migrationBuilder.Sql(
                @"ALTER TABLE ""SosSignals"" ALTER COLUMN ""Location"" TYPE geography(Point, 4326) USING ST_SetSRID(""Location"", 4326)::geography(Point, 4326);");

            migrationBuilder.AddColumn<string>(
                name: "ProblemCode",
                table: "SosSignals",
                type: "text",
                nullable: false,
                defaultValue: "OTHER");

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAt",
                table: "SosSignals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RideId",
                table: "SosSignals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "SosSignals",
                type: "text",
                nullable: false,
                defaultValue: "App");

            migrationBuilder.CreateIndex(
                name: "IX_Users_LastKnownLocation",
                table: "Users",
                column: "LastKnownLocation")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_SosSignals_Location",
                table: "SosSignals",
                column: "Location")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_SosSignals_RideId",
                table: "SosSignals",
                column: "RideId");

            migrationBuilder.AddForeignKey(
                name: "FK_SosSignals_Rides_RideId",
                table: "SosSignals",
                column: "RideId",
                principalTable: "Rides",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SosSignals_Rides_RideId",
                table: "SosSignals");

            migrationBuilder.DropIndex(
                name: "IX_Users_LastKnownLocation",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_SosSignals_Location",
                table: "SosSignals");

            migrationBuilder.DropIndex(
                name: "IX_SosSignals_RideId",
                table: "SosSignals");

            migrationBuilder.DropColumn(
                name: "ProblemCode",
                table: "SosSignals");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                table: "SosSignals");

            migrationBuilder.DropColumn(
                name: "RideId",
                table: "SosSignals");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "SosSignals");

            migrationBuilder.Sql(
                @"ALTER TABLE ""Users"" ALTER COLUMN ""LastKnownLocation"" TYPE geometry USING ""LastKnownLocation""::geometry;");

            migrationBuilder.Sql(
                @"ALTER TABLE ""SosSignals"" ALTER COLUMN ""Location"" TYPE geometry USING ""Location""::geometry;");
        }
    }
}
