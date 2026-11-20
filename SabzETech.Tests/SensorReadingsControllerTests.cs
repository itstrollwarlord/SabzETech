using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabzETech.Controllers;
using SabzETech.Data;
using SabzETech.DTOs;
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
            var controller = new SensorReadingsController(context, riskService);

            // 2. ACT
            var response = await controller.GetLatestReading("ESP32-NONEXISTENT");

            // 3. ASSERT
            Assert.IsType<NotFoundObjectResult>(response.Result);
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
            var controller = new SensorReadingsController(context, riskService);

            // 2. ACT
            var response = await controller.GetLatestReading("ESP32-FIELD-01");

            // 3. ASSERT
            var okResult = Assert.IsType<OkObjectResult>(response.Result);
            var dto = Assert.IsType<SensorReadingResponseDto>(okResult.Value);
            Assert.Equal("ESP32-FIELD-01", dto.DeviceCode);
            Assert.Equal(50.0, dto.SoilMoisture);
        }
    }
} 