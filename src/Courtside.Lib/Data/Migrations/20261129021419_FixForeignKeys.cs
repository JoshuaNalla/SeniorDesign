using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SeniorDesign.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Motions_Sessions_SessionData",
                table: "Motions");

            migrationBuilder.DropForeignKey(
                name: "FK_Players_UserSettings_SettingsData",
                table: "Players");

            migrationBuilder.DropForeignKey(
                name: "FK_SensorFiles_Motions_MotionData",
                table: "SensorFiles");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Players_PlayerData",
                table: "Sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Thresholds_ThresholdData",
                table: "Sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_VideoFiles_Motions_MotionData",
                table: "VideoFiles");

            migrationBuilder.RenameColumn(
                name: "MotionData",
                table: "VideoFiles",
                newName: "Motion_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VideoFiles_MotionData",
                table: "VideoFiles",
                newName: "IX_VideoFiles_Motion_ID");

            migrationBuilder.RenameColumn(
                name: "ThresholdData",
                table: "Sessions",
                newName: "Threshold_ID");

            migrationBuilder.RenameColumn(
                name: "PlayerData",
                table: "Sessions",
                newName: "Player_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Sessions_ThresholdData",
                table: "Sessions",
                newName: "IX_Sessions_Threshold_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Sessions_PlayerData",
                table: "Sessions",
                newName: "IX_Sessions_Player_ID");

            migrationBuilder.RenameColumn(
                name: "MotionData",
                table: "SensorFiles",
                newName: "Motion_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SensorFiles_MotionData",
                table: "SensorFiles",
                newName: "IX_SensorFiles_Motion_ID");

            migrationBuilder.RenameColumn(
                name: "SettingsData",
                table: "Players",
                newName: "Settings_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Players_SettingsData",
                table: "Players",
                newName: "IX_Players_Settings_ID");

            migrationBuilder.RenameColumn(
                name: "SessionData",
                table: "Motions",
                newName: "Session_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Motions_SessionData",
                table: "Motions",
                newName: "IX_Motions_Session_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_Motions_Sessions_Session_ID",
                table: "Motions",
                column: "Session_ID",
                principalTable: "Sessions",
                principalColumn: "Session_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players",
                column: "Settings_ID",
                principalTable: "UserSettings",
                principalColumn: "Setting_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SensorFiles_Motions_Motion_ID",
                table: "SensorFiles",
                column: "Motion_ID",
                principalTable: "Motions",
                principalColumn: "Motion_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Players_Player_ID",
                table: "Sessions",
                column: "Player_ID",
                principalTable: "Players",
                principalColumn: "Player_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions",
                column: "Threshold_ID",
                principalTable: "Thresholds",
                principalColumn: "Threshold_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_VideoFiles_Motions_Motion_ID",
                table: "VideoFiles",
                column: "Motion_ID",
                principalTable: "Motions",
                principalColumn: "Motion_ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Motions_Sessions_Session_ID",
                table: "Motions");

            migrationBuilder.DropForeignKey(
                name: "FK_Players_UserSettings_Settings_ID",
                table: "Players");

            migrationBuilder.DropForeignKey(
                name: "FK_SensorFiles_Motions_Motion_ID",
                table: "SensorFiles");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Players_Player_ID",
                table: "Sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Thresholds_Threshold_ID",
                table: "Sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_VideoFiles_Motions_Motion_ID",
                table: "VideoFiles");

            migrationBuilder.RenameColumn(
                name: "Motion_ID",
                table: "VideoFiles",
                newName: "MotionData");

            migrationBuilder.RenameIndex(
                name: "IX_VideoFiles_Motion_ID",
                table: "VideoFiles",
                newName: "IX_VideoFiles_MotionData");

            migrationBuilder.RenameColumn(
                name: "Threshold_ID",
                table: "Sessions",
                newName: "ThresholdData");

            migrationBuilder.RenameColumn(
                name: "Player_ID",
                table: "Sessions",
                newName: "PlayerData");

            migrationBuilder.RenameIndex(
                name: "IX_Sessions_Threshold_ID",
                table: "Sessions",
                newName: "IX_Sessions_ThresholdData");

            migrationBuilder.RenameIndex(
                name: "IX_Sessions_Player_ID",
                table: "Sessions",
                newName: "IX_Sessions_PlayerData");

            migrationBuilder.RenameColumn(
                name: "Motion_ID",
                table: "SensorFiles",
                newName: "MotionData");

            migrationBuilder.RenameIndex(
                name: "IX_SensorFiles_Motion_ID",
                table: "SensorFiles",
                newName: "IX_SensorFiles_MotionData");

            migrationBuilder.RenameColumn(
                name: "Settings_ID",
                table: "Players",
                newName: "SettingsData");

            migrationBuilder.RenameIndex(
                name: "IX_Players_Settings_ID",
                table: "Players",
                newName: "IX_Players_SettingsData");

            migrationBuilder.RenameColumn(
                name: "Session_ID",
                table: "Motions",
                newName: "SessionData");

            migrationBuilder.RenameIndex(
                name: "IX_Motions_Session_ID",
                table: "Motions",
                newName: "IX_Motions_SessionData");

            migrationBuilder.AddForeignKey(
                name: "FK_Motions_Sessions_SessionData",
                table: "Motions",
                column: "SessionData",
                principalTable: "Sessions",
                principalColumn: "Session_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Players_UserSettings_SettingsData",
                table: "Players",
                column: "SettingsData",
                principalTable: "UserSettings",
                principalColumn: "Setting_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SensorFiles_Motions_MotionData",
                table: "SensorFiles",
                column: "MotionData",
                principalTable: "Motions",
                principalColumn: "Motion_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Players_PlayerData",
                table: "Sessions",
                column: "PlayerData",
                principalTable: "Players",
                principalColumn: "Player_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Thresholds_ThresholdData",
                table: "Sessions",
                column: "ThresholdData",
                principalTable: "Thresholds",
                principalColumn: "Threshold_ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_VideoFiles_Motions_MotionData",
                table: "VideoFiles",
                column: "MotionData",
                principalTable: "Motions",
                principalColumn: "Motion_ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
