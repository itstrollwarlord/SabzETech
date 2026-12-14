using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SabzETech.Migrations
{
    /// <inheritdoc />
    public partial class HardenTelemetryAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SensorReadings_DeviceId",
                table: "SensorReadings");

            migrationBuilder.RenameColumn(
                name: "variety",
                table: "Crops",
                newName: "Variety");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReceivedAtUtc",
                table: "SensorReadings",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.Sql("UPDATE [SensorReadings] SET [ReceivedAtUtc] = [Timestamp];");

            migrationBuilder.AddColumn<string>(
                name: "StationCode",
                table: "MonitoringStations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "DeviceCode",
                table: "Devices",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_SensorReadings_DeviceId_Timestamp",
                table: "SensorReadings",
                columns: new[] { "DeviceId", "Timestamp" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_DeviceCode",
                table: "Devices",
                column: "DeviceCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SensorReadings_DeviceId_Timestamp",
                table: "SensorReadings");

            migrationBuilder.DropIndex(
                name: "IX_Devices_DeviceCode",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "ReceivedAtUtc",
                table: "SensorReadings");

            migrationBuilder.DropColumn(
                name: "StationCode",
                table: "MonitoringStations");

            migrationBuilder.RenameColumn(
                name: "Variety",
                table: "Crops",
                newName: "variety");

            migrationBuilder.AlterColumn<string>(
                name: "DeviceCode",
                table: "Devices",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.CreateIndex(
                name: "IX_SensorReadings_DeviceId",
                table: "SensorReadings",
                column: "DeviceId");
        }
    }
}