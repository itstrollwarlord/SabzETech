using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.DTOs;
using SabzETech.Models;
using SabzETech.Services;

namespace SabzETech.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SensorReadingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IRiskEvaluationService _riskService;

        public SensorReadingsController(ApplicationDbContext context, IRiskEvaluationService riskService)
        {
            _context = context;
            _riskService = riskService;
        }



        [HttpGet]
        public async Task<IActionResult> GetSensorReadings()
        {
            var readings = await _context.SensorReadings
                .AsNoTracking()
                .ToListAsync();

            return Ok(readings);
        }

        // POST: api/SensorReadings
        [HttpPost]
        public async Task<IActionResult> PostReading([FromBody] SensorReadingDTO dto)
        {
            var device = await _context.Devices
                .Include(d => d.MonitoringStation)
                .ThenInclude(m => m.Crop)
                .FirstOrDefaultAsync(d => d.DeviceCode == dto.DeviceCode);

            if (device == null)
            {
                return NotFound(new { message = $"Device '{dto.DeviceCode}' is not registered." });
            }

            var reading = new SensorReading
            {
                DeviceId = device.Id,
                SoilMoisture = dto.SoilMoisture,
                PHlevel = dto.PHlevel,
                LightIntensity = dto.LightIntensity,
                AirTemperature = dto.AirTemperature,
                AirHumidity = dto.AirHumidity,
                Timestamp = DateTime.UtcNow
            };

            _context.SensorReadings.Add(reading);
            await _context.SaveChangesAsync();

            // Evaluate thresholds
            await _riskService.EvaluateReadingAsync(reading, device.MonitoringStation);

            return Ok(new { message = "Sensor reading saved and evaluated successfully.", readingId = reading.Id });
        }

        // GET: api/SensorReadings/latest/ESP32-FIELD-01
        [HttpGet("latest/{deviceCode}")]
        public async Task<ActionResult<SensorReadingResponseDto>> GetLatestReading(string deviceCode)
        {
            var latest = await _context.SensorReadings
                .Include(s => s.Device)
                .Where(s => s.Device.DeviceCode == deviceCode)
                .OrderByDescending(s => s.Timestamp)
                .Select(s => new SensorReadingResponseDto
                {
                    Id = s.Id,
                    DeviceCode = s.Device.DeviceCode,
                    SoilMoisture = s.SoilMoisture,
                    PHLevel = s.PHlevel,
                    LightIntensity = s.LightIntensity,
                    AirTemperature = s.AirTemperature,
                    AirHumidity = s.AirHumidity,
                    Timestamp = s.Timestamp
                })
                .FirstOrDefaultAsync();

            if (latest == null)
            {
                return NotFound(new { message = $"No sensor readings found for device code '{deviceCode}'." });
            }

            return Ok(latest);
        }

        // GET: api/SensorReadings/history/ESP32-FIELD-01?hours=24
        [HttpGet("history/{deviceCode}")]
        public async Task<ActionResult<IEnumerable<SensorReadingResponseDto>>> GetReadingHistory(string deviceCode, [FromQuery] int hours = 24)
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-hours);

            var history = await _context.SensorReadings
                .Include(s => s.Device)
                .Where(s => s.Device.DeviceCode == deviceCode && s.Timestamp >= cutoffTime)
                .OrderBy(s => s.Timestamp)
                .Select(s => new SensorReadingResponseDto
                {
                    Id = s.Id,
                    DeviceCode = s.Device.DeviceCode,
                    SoilMoisture = s.SoilMoisture,
                    PHLevel = s.PHlevel,
                    LightIntensity = s.LightIntensity,
                    AirTemperature = s.AirTemperature,
                    AirHumidity = s.AirHumidity,
                    Timestamp = s.Timestamp
                })
                .ToListAsync();

            return Ok(history);
        }
    }
}