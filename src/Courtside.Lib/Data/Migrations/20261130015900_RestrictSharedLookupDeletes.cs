using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SeniorDesign.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestrictSharedLookupDeletes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions");

            migrationBuilder.AddForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players",
                column: "Settings_ID",
                principalTable: "UserSettings",
                principalColumn: "Setting_ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions",
                column: "Threshold_ID",
                principalTable: "Thresholds",
                principalColumn: "Threshold_ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions");

            migrationBuilder.AddForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players",
                column: "Settings_ID",
                principalTable: "UserSettings",
                principalColumn: "Setting_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions",
                column: "Threshold_ID",
                principalTable: "Thresholds",
                principalColumn: "Threshold_ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
