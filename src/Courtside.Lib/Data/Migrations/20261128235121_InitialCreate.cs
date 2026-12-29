using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SeniorDesign.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Thresholds",
                columns: table => new
                {
                    Threshold_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    XPositionCap = table.Column<double>(type: "REAL", nullable: false),
                    YPositionCap = table.Column<double>(type: "REAL", nullable: false),
                    ZPositionCap = table.Column<double>(type: "REAL", nullable: false),
                    XVelocityCap = table.Column<double>(type: "REAL", nullable: false),
                    YVelocityCap = table.Column<double>(type: "REAL", nullable: false),
                    ZVelocityCap = table.Column<double>(type: "REAL", nullable: false),
                    XAccelerationCap = table.Column<double>(type: "REAL", nullable: false),
                    YAccelerationCap = table.Column<double>(type: "REAL", nullable: false),
                    ZAccelerationCap = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Thresholds", x => x.Threshold_ID);
                });

            migrationBuilder.CreateTable(
                name: "UserSettings",
                columns: table => new
                {
                    Setting_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BeepStyle = table.Column<string>(type: "TEXT", nullable: false),
                    UnitSystem = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSettings", x => x.Setting_ID);
                });

            migrationBuilder.CreateTable(
                name: "Players",
                columns: table => new
                {
                    Player_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Age = table.Column<int>(type: "INTEGER", nullable: false),
                    Height = table.Column<double>(type: "REAL", nullable: false),
                    Sex = table.Column<string>(type: "TEXT", nullable: false),
                    SettingsData = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Players", x => x.Player_ID);
                    table.ForeignKey(
                        name: "FK_Players_UserSettings_SettingsData",
                        column: x => x.SettingsData,
                        principalTable: "UserSettings",
                        principalColumn: "Setting_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Session_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Type = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Duration_s = table.Column<double>(type: "REAL", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ThresholdData = table.Column<int>(type: "INTEGER", nullable: false),
                    PlayerData = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Session_ID);
                    table.ForeignKey(
                        name: "FK_Sessions_Players_PlayerData",
                        column: x => x.PlayerData,
                        principalTable: "Players",
                        principalColumn: "Player_ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Sessions_Thresholds_ThresholdData",
                        column: x => x.ThresholdData,
                        principalTable: "Thresholds",
                        principalColumn: "Threshold_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Motions",
                columns: table => new
                {
                    Motion_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IncomingBallSpeed_m_s = table.Column<double>(type: "REAL", nullable: false),
                    OutgoingBallSpeed_m_s = table.Column<double>(type: "REAL", nullable: false),
                    SessionData = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Motions", x => x.Motion_ID);
                    table.ForeignKey(
                        name: "FK_Motions_Sessions_SessionData",
                        column: x => x.SessionData,
                        principalTable: "Sessions",
                        principalColumn: "Session_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SensorFiles",
                columns: table => new
                {
                    File_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FilePath = table.Column<string>(type: "TEXT", nullable: false),
                    Size_KB = table.Column<double>(type: "REAL", nullable: false),
                    FileType = table.Column<string>(type: "TEXT", nullable: false),
                    MotionData = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SensorFiles", x => x.File_ID);
                    table.ForeignKey(
                        name: "FK_SensorFiles_Motions_MotionData",
                        column: x => x.MotionData,
                        principalTable: "Motions",
                        principalColumn: "Motion_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VideoFiles",
                columns: table => new
                {
                    File_ID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Length_s = table.Column<double>(type: "REAL", nullable: false),
                    resolutionWidth = table.Column<int>(type: "INTEGER", nullable: false),
                    resolutionHeight = table.Column<int>(type: "INTEGER", nullable: false),
                    FrameRate = table.Column<double>(type: "REAL", nullable: false),
                    FilePath = table.Column<string>(type: "TEXT", nullable: false),
                    Size_KB = table.Column<double>(type: "REAL", nullable: false),
                    FileType = table.Column<string>(type: "TEXT", nullable: false),
                    MotionData = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoFiles", x => x.File_ID);
                    table.ForeignKey(
                        name: "FK_VideoFiles_Motions_MotionData",
                        column: x => x.MotionData,
                        principalTable: "Motions",
                        principalColumn: "Motion_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Motions_SessionData",
                table: "Motions",
                column: "SessionData");

            migrationBuilder.CreateIndex(
                name: "IX_Players_SettingsData",
                table: "Players",
                column: "SettingsData");

            migrationBuilder.CreateIndex(
                name: "IX_SensorFiles_MotionData",
                table: "SensorFiles",
                column: "MotionData");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_PlayerData",
                table: "Sessions",
                column: "PlayerData");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_ThresholdData",
                table: "Sessions",
                column: "ThresholdData");

            migrationBuilder.CreateIndex(
                name: "IX_VideoFiles_MotionData",
                table: "VideoFiles",
                column: "MotionData");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SensorFiles");

            migrationBuilder.DropTable(
                name: "VideoFiles");

            migrationBuilder.DropTable(
                name: "Motions");

            migrationBuilder.DropTable(
                name: "Sessions");

            migrationBuilder.DropTable(
                name: "Players");

            migrationBuilder.DropTable(
                name: "Thresholds");

            migrationBuilder.DropTable(
                name: "UserSettings");
        }
    }
}
