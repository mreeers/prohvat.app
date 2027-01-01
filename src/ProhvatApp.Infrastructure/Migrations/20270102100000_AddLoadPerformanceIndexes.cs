using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProhvatApp.Infrastructure.Persistence;

#nullable disable

namespace ProhvatApp.Infrastructure.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20270102100000_AddLoadPerformanceIndexes")]
    public partial class AddLoadPerformanceIndexes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Comments_TargetId",
                table: "Comments",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_Likes_TargetId",
                table: "Likes",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_Rides_EventDate",
                table: "Rides",
                column: "EventDate");

            migrationBuilder.CreateIndex(
                name: "IX_Rides_CityId_EventDate",
                table: "Rides",
                columns: new[] { "CityId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Rides_Season_EventDate",
                table: "Rides",
                columns: new[] { "Season", "EventDate" });

            migrationBuilder.DropIndex(
                name: "IX_Rides_CityId",
                table: "Rides");

            migrationBuilder.CreateIndex(
                name: "IX_Users_VisibleOnMap_LocationUpdatedAt",
                table: "Users",
                column: "LocationUpdatedAt",
                filter: "\"IsVisibleOnMap\" AND \"LastKnownLocation\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_LookingForCompany_Since",
                table: "Users",
                column: "LookingForCompanySince",
                filter: "\"IsLookingForCompany\" AND \"LastKnownLocation\" IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Comments_TargetId",
                table: "Comments");

            migrationBuilder.DropIndex(
                name: "IX_Likes_TargetId",
                table: "Likes");

            migrationBuilder.DropIndex(
                name: "IX_Rides_EventDate",
                table: "Rides");

            migrationBuilder.DropIndex(
                name: "IX_Rides_CityId_EventDate",
                table: "Rides");

            migrationBuilder.DropIndex(
                name: "IX_Rides_Season_EventDate",
                table: "Rides");

            migrationBuilder.CreateIndex(
                name: "IX_Rides_CityId",
                table: "Rides",
                column: "CityId");

            migrationBuilder.DropIndex(
                name: "IX_Users_VisibleOnMap_LocationUpdatedAt",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_LookingForCompany_Since",
                table: "Users");
        }
    }
}
