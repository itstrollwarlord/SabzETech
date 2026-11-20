using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.Models;
using SabzETech.Services;
using Xunit;

namespace SabzETech.Tests
{
    public class RiskEvaluationServiceTests
    {
        private ApplicationDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        [Fact]
        public async Task EvaluateReading_ShouldCreateFungalAlert_WhenThresholdsBreached()
        {
            // 1. ARRANGE
            using var context = GetInMemoryDbContext();

            var crop = new Crop
            {
                Id = 1,
                Name = "Tomato",
                MaxHumidity = 80.0,
                MaxTemperature = 25.0,
                MaxSoilMoisture = 70.0,
                MinSoilMoisture = 20.0
            };

            var station = new MonitoringStation
            {
                Id = 1,
                Name = "Station Alpha",
                Crop = crop
            };

            var device = new Device
            {
                Id = 10,
                MonitoringStation = station
            };

            context.Crops.Add(crop);
            context.MonitoringStations.Add(station);
            context.Devices.Add(device);
            await context.SaveChangesAsync();

            var service = new RiskEvaluationService(context);

            var breachingReading = new SensorReading
            {
                DeviceId = 10,
                AirTemperature = 28.5, // > MaxTemperature (25.0)
                AirHumidity = 85.0,    // > MaxHumidity (80.0)
                SoilMoisture = 75.0,   // > MaxSoilMoisture (70.0)
                Timestamp = DateTime.UtcNow
            };

            // 2. ACT
            await service.EvaluateAndRecordRisksAsync(breachingReading);

            // 3. ASSERT
            var generatedAlert = await context.Alerts.FirstOrDefaultAsync();

            Assert.NotNull(generatedAlert);
            Assert.Equal("Fungal Risk", generatedAlert.Type);
            Assert.Equal("High", generatedAlert.Severity);
            Assert.False(generatedAlert.IsResolved);
        }

        [Fact]
        public async Task EvaluateReading_ShouldNotCreateAlert_WhenTelemetryIsOptimal()
        {
            // 1. ARRANGE
            using var context = GetInMemoryDbContext();

            var crop = new Crop
            {
                Id = 2,
                Name = "Wheat",
                MaxHumidity = 80.0,
                MaxTemperature = 30.0,
                MaxSoilMoisture = 80.0,
                MinSoilMoisture = 30.0
            };

            var station = new MonitoringStation
            {
                Id = 2,
                Name = "Station Beta",
                Crop = crop
            };

            var device = new Device
            {
                Id = 20,
                MonitoringStation = station
            };

            context.Crops.Add(crop);
            context.MonitoringStations.Add(station);
            context.Devices.Add(device);
            await context.SaveChangesAsync();

            var service = new RiskEvaluationService(context);

            var optimalReading = new SensorReading
            {
                DeviceId = 20,
                AirTemperature = 22.0,
                AirHumidity = 50.0,
                SoilMoisture = 50.0,
                Timestamp = DateTime.UtcNow
            };

            // 2. ACT
            await service.EvaluateAndRecordRisksAsync(optimalReading);

            // 3. ASSERT
            var count = await context.Alerts.CountAsync();
            Assert.Equal(0, count);
        }
    }
}