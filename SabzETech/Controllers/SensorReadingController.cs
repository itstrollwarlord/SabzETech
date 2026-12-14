using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
        private readonly ILogger<SensorReadingsController> _logger;

        public SensorReadingsController(
            ApplicationDbContext context,
            IRiskEvaluationService riskService,
            ILogger<SensorReadingsController> logger)
        {
            _context = context;
            _riskService = riskService;
            _logger = logger;
        }

        private static object BuildEvaluatedPayload(SensorReading r, string deviceCode)
        {
            var active = ImageAnalysisController.GetOrCreateActive(deviceCode);
            var t = active.Thresholds;

            return new
            {
                id = r.Id,
                deviceId = r.DeviceId,
                deviceCode = deviceCode,
                soilMoisture = r.SoilMoisture,
                pHlevel = r.PHlevel,
                lightIntensity = r.LightIntensity,
                airTemperature = r.AirTemperature,
                airHumidity = r.AirHumidity,
                timestamp = r.Timestamp,
                receivedAtUtc = r.ReceivedAtUtc,
                activePlant = active,
                thresholds = t,
                statuses = new
                {
                    soilMoisture = ImageAnalysisController.EvaluateStatus(r.SoilMoisture, t.SoilMoisture),
                    lightIntensity = ImageAnalysisController.EvaluateStatus(r.LightIntensity, t.LightIntensity),
                    airTemperature = ImageAnalysisController.EvaluateStatus(r.AirTemperature, t.AirTemperature),
                    airHumidity = ImageAnalysisController.EvaluateStatus(r.AirHumidity, t.AirHumidity)
                }
            };
        }

        // GET: api/SensorReadings
        [HttpGet]
        public async Task<IActionResult> GetSensorReadings()
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            var result = await strategy.ExecuteAsync(async () =>
            {
                var readings = await _context.SensorReadings
                    .AsNoTracking()
                    .Include(r => r.Device)
                    .OrderByDescending(r => r.Timestamp)
                    .Take(200)
                    .ToListAsync();

                return readings
                    .Select(r => BuildEvaluatedPayload(r, r.Device?.DeviceCode ?? "ESP32-FIELD-01"))
                    .ToList();
            });

            return Ok(result);
        }

        // POST: api/SensorReadings
        [HttpPost]
        public async Task<IActionResult> PostReading([FromBody] SensorReadingDTO dto)
        {
            const int MaxFutureTimestampMinutes = 5;
            const int MaxPastTimestampDays = 30;
            var nowUtc = DateTime.UtcNow;

            DateTime readingTimestamp;
            if (dto.Timestamp.HasValue)
            {
                var rawTs = dto.Timestamp.Value;
                var incomingUtc = rawTs.Kind switch
                {
                    DateTimeKind.Utc => rawTs,
                    DateTimeKind.Unspecified => DateTime.SpecifyKind(rawTs, DateTimeKind.Utc),
                    _ => rawTs.ToUniversalTime()
                };

                if (incomingUtc > nowUtc.AddMinutes(MaxFutureTimestampMinutes))
                {
                    return BadRequest(new { message = $"Timestamp cannot be more than {MaxFutureTimestampMinutes} minutes in the future." });
                }

                if (incomingUtc < nowUtc.AddDays(-MaxPastTimestampDays))
                {
                    return BadRequest(new { message = $"Timestamp cannot be older than {MaxPastTimestampDays} days." });
                }

                readingTimestamp = incomingUtc;
            }
            else
            {
                readingTimestamp = nowUtc;
            }

            var strategy = _context.Database.CreateExecutionStrategy();

            try
            {
                var outcome = await strategy.ExecuteAsync(async () =>
                {
                    var device = await _context.Devices
                        .Include(d => d.MonitoringStation)
                        .ThenInclude(m => m.Crop)
                        .FirstOrDefaultAsync(d => d.DeviceCode == dto.DeviceCode);

                    if (device == null)
                    {
                        return (Status: "NotFound", DeviceCode: dto.DeviceCode, Reading: (SensorReading?)null);
                    }

                    bool alreadyExists = await _context.SensorReadings
                        .AnyAsync(r => r.DeviceId == device.Id && r.Timestamp == readingTimestamp);

                    if (alreadyExists)
                    {
                        return (Status: "Duplicate", DeviceCode: device.DeviceCode, Reading: (SensorReading?)null);
                    }

                    var reading = new SensorReading
                    {
                        DeviceId = device.Id,
                        SoilMoisture = dto.SoilMoisture!.Value,
                        PHlevel = dto.PHlevel!.Value,
                        LightIntensity = dto.LightIntensity!.Value,
                        AirTemperature = dto.AirTemperature!.Value,
                        AirHumidity = dto.AirHumidity!.Value,
                        Timestamp = readingTimestamp,
                        ReceivedAtUtc = nowUtc
                    };

                    _context.SensorReadings.Add(reading);
                    await _context.SaveChangesAsync();
                    await _riskService.EvaluateAndRecordRisksAsync(reading, device.MonitoringStation);

                    return (Status: "Ok", DeviceCode: device.DeviceCode, Reading: (SensorReading?)reading);
                });

                if (outcome.Status == "NotFound")
                {
                    return NotFound(new { message = $"Device '{outcome.DeviceCode}' is not registered." });
                }

                if (outcome.Status == "Duplicate")
                {
                    return Conflict(new { message = "Duplicate sensor reading for this device and timestamp." });
                }

                var savedReading = outcome.Reading!;
                var active = ImageAnalysisController.GetOrCreateActive(outcome.DeviceCode);

                return Ok(new
                {
                    message = "Sensor reading saved and evaluated successfully.",
                    readingId = savedReading.Id,
                    activePlant = active,
                    statuses = new
                    {
                        soilMoisture = ImageAnalysisController.EvaluateStatus(savedReading.SoilMoisture, active.Thresholds.SoilMoisture),
                        lightIntensity = ImageAnalysisController.EvaluateStatus(savedReading.LightIntensity, active.Thresholds.LightIntensity),
                        airTemperature = ImageAnalysisController.EvaluateStatus(savedReading.AirTemperature, active.Thresholds.AirTemperature),
                        airHumidity = ImageAnalysisController.EvaluateStatus(savedReading.AirHumidity, active.Thresholds.AirHumidity)
                    }
                });
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Duplicate sensor reading detected by database constraint." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Transient or SQL failure while saving reading for device {DeviceCode}", dto.DeviceCode);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    message = "SQL Server connection interrupted during handshake or write. Please retry.",
                    deviceCode = dto.DeviceCode,
                    detail = ex.InnerException?.Message ?? ex.Message
                });
            }
        }

        // GET: api/SensorReadings/latest/ESP32-FIELD-01
        [HttpGet("latest/{deviceCode}")]
        public async Task<IActionResult> GetLatestReading(string deviceCode)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            var latest = await strategy.ExecuteAsync(async () =>
                await _context.SensorReadings
                    .AsNoTracking()
                    .Include(s => s.Device)
                    .Where(s => s.Device.DeviceCode == deviceCode)
                    .OrderByDescending(s => s.Timestamp)
                    .FirstOrDefaultAsync());

            if (latest == null)
            {
                return NotFound(new { message = $"No sensor readings found for device code '{deviceCode}'." });
            }

            return Ok(BuildEvaluatedPayload(latest, latest.Device?.DeviceCode ?? deviceCode));
        }

        // GET: api/SensorReadings/history/ESP32-FIELD-01?hours=24
        [HttpGet("history/{deviceCode}")]
        public async Task<IActionResult> GetReadingHistory(string deviceCode, [FromQuery] int hours = 24)
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-hours);
            var strategy = _context.Database.CreateExecutionStrategy();

            var result = await strategy.ExecuteAsync(async () =>
            {
                var history = await _context.SensorReadings
                    .AsNoTracking()
                    .Include(s => s.Device)
                    .Where(s => s.Device.DeviceCode == deviceCode && s.Timestamp >= cutoffTime)
                    .OrderBy(s => s.Timestamp)
                    .ToListAsync();

                return history
                    .Select(s => BuildEvaluatedPayload(s, s.Device?.DeviceCode ?? deviceCode))
                    .ToList();
            });

            return Ok(result);
        }
    }
}