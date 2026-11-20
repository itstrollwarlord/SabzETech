using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.DTOs;

namespace SabzETech.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DashboardController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Dashboard/summary
        [HttpGet("summary")]
        public async Task<ActionResult<DashboardSummaryDto>> GetSummary()
        {
            var today = DateTime.UtcNow.Date;

            var activeAlertsCount = await _context.Alerts.CountAsync(a => !a.IsResolved);

            var todayReadings = await _context.SensorReadings
                .Where(r => r.Timestamp >= today)
                .ToListAsync();

            int totalReadings = todayReadings.Count;
            double avgMoisture = totalReadings > 0 ? todayReadings.Average(r => r.SoilMoisture) : 0.0;
            double avgTemp = totalReadings > 0 ? todayReadings.Average(r => r.AirTemperature) : 0.0;

            string status = activeAlertsCount switch
            {
                0 => "Optimal",
                <= 2 => "Warning",
                _ => "Critical Risk"
            };

            var summary = new DashboardSummaryDto
            {
                TotalActiveAlerts = activeAlertsCount,
                TotalReadingsToday = totalReadings,
                AverageSoilMoistureToday = Math.Round(avgMoisture, 2),
                AverageAirTemperatureToday = Math.Round(avgTemp, 2),
                OverallFieldStatus = status
            };

            return Ok(summary);
        }
    }
}