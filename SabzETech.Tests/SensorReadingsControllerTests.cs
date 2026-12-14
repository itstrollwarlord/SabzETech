using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SabzETech.Controllers;
using SabzETech.Data;
using SabzETech.Models;
using SabzETech.Services;
using Xunit;

namespace SabzETech.Tests
{
    public class SensorReadingsControllerTests
    {
        private ApplicationDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        [Fact]
        public async Task GetLatestReading_Returns404NotFound_WhenDeviceDoesNotExist()
        {
            // 1. ARRANGE
            using var context = GetInMemoryDbContext();
            var riskService = new RiskEvaluationService(context);
            var controller = new SensorReadingsController(
                context,
                riskService,
                NullLogger<SensorReadingsController>.Instance);

            // 2. ACT
            var response = await controller.GetLatestReading("ESP32-NONEXISTENT");

            // 3. ASSERT
            Assert.IsType<NotFoundObjectResult>(response);
        }

        [Fact]
        public async Task GetLatestReading_Returns200OK_WithLatestPayload()
        {
            // 1. ARRANGE
            using var context = GetInMemoryDbContext();

            var device = new Device { Id = 1, DeviceCode = "ESP32-FIELD-01" };
            context.Devices.Add(device);

            context.SensorReadings.Add(new SensorReading
            {
                DeviceId = 1,
                Device = device,
                SoilMoisture = 50.0,
                Timestamp = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            var riskService = new RiskEvaluationService(context);
            var controller = new SensorReadingsController(
                context,
                riskService,
                NullLogger<SensorReadingsController>.Instance);

            // 2. ACT
            var response = await controller.GetLatestReading("ESP32-FIELD-01");

            // 3. ASSERT
            var okResult = Assert.IsType<OkObjectResult>(response);
            Assert.NotNull(okResult.Value);

            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
            var root = doc.RootElement;

            Assert.Equal("ESP32-FIELD-01", root.GetProperty("deviceCode").GetString());
            Assert.Equal(50.0, root.GetProperty("soilMoisture").GetDouble());
            Assert.True(root.TryGetProperty("activePlant", out _));
            Assert.True(root.TryGetProperty("thresholds", out _));
            Assert.True(root.TryGetProperty("statuses", out _));
        }
    }
}