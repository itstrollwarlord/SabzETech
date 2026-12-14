using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.Models;

namespace SabzETech.Services
{
    public class RiskEvaluationService : IRiskEvaluationService
    {
        private readonly ApplicationDbContext _context;

        public RiskEvaluationService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task EvaluateAndRecordRisksAsync(SensorReading reading, MonitoringStation? preloadedStation = null)
        {
            var station = preloadedStation;

            if (station?.Crop == null)
            {
                var deviceWithStation = await _context.Devices
                    .Include(d => d.MonitoringStation)
                    .ThenInclude(s => s.Crop)
                    .FirstOrDefaultAsync(d => d.Id == reading.DeviceId);

                station = deviceWithStation?.MonitoringStation;
            }

            if (station?.Crop == null)
            {
                return;
            }

            var crop = station.Crop;
            bool hasNewAlerts = false;

            // Rule 1: High Fungal Risk (High humidity + high temp + high soil moisture)
            bool isHighHumidity = reading.AirHumidity > crop.MaxHumidity;
            bool isWarmTemperature = reading.AirTemperature > crop.MaxTemperature;
            bool isElevatedMoisture = reading.SoilMoisture > crop.MaxSoilMoisture;

            if (isHighHumidity && isWarmTemperature && isElevatedMoisture)
            {
                bool existingFungalAlert = await _context.Alerts
                    .AnyAsync(a => a.MonitoringStationId == station.Id
                                && a.Type == "Fungal Risk"
                                && !a.IsResolved);

                if (!existingFungalAlert)
                {
                    _context.Alerts.Add(new Alert
                    {
                        MonitoringStationId = station.Id,
                        Type = "Fungal Risk",
                        Severity = "High",
                        Message = $"High fungal risk detected for {crop.Name} at station '{station.Name}'. Combined temperature, humidity, and moisture bounds exceeded.",
                        IsResolved = false,
                        CreatedAt = DateTime.UtcNow
                    });
                    hasNewAlerts = true;
                }
            }

            // Rule 2: Drought / Low Soil Moisture Risk
            if (reading.SoilMoisture < crop.MinSoilMoisture)
            {
                bool existingDroughtAlert = await _context.Alerts
                    .AnyAsync(a => a.MonitoringStationId == station.Id
                                && a.Type == "Drought Risk"
                                && !a.IsResolved);

                if (!existingDroughtAlert)
                {
                    _context.Alerts.Add(new Alert
                    {
                        MonitoringStationId = station.Id,
                        Type = "Drought Risk",
                        Severity = "Medium",
                        Message = $"Low soil moisture detected ({reading.SoilMoisture}%) for {crop.Name} at station '{station.Name}'. Irrigation required.",
                        IsResolved = false,
                        CreatedAt = DateTime.UtcNow
                    });
                    hasNewAlerts = true;
                }
            }

            if (hasNewAlerts)
            {
                await _context.SaveChangesAsync();
            }
        }
    }
}