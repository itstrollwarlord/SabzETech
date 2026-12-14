using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.DTOs;

namespace SabzETech.Services
{
    public class AlertService : IAlertService
    {
        private readonly ApplicationDbContext _context;

        public AlertService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<AlertResponseDto>> GetActiveAlertsAsync()
        {
            return await _context.Alerts
                .Include(a => a.MonitoringStation)
                .ThenInclude(m => m.Crop)
                .Where(a => !a.IsResolved)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => new AlertResponseDto
                {
                    Id = a.Id,
                    Type = a.Type,
                    Severity = a.Severity,
                    Message = a.Message,
                    IsResolved = a.IsResolved,
                    CreatedAt = a.CreatedAt,
                    MonitoringStationId = a.MonitoringStationId,
                    StationName = a.MonitoringStation != null ? a.MonitoringStation.Name : "Unknown",
                    CropName = a.MonitoringStation != null && a.MonitoringStation.Crop != null
                        ? a.MonitoringStation.Crop.Name
                        : "Unknown"
                })
                .ToListAsync();
        }

        public async Task<IEnumerable<AlertResponseDto>> GetAlertHistoryAsync(int count = 50)
        {
            return await _context.Alerts
                .Include(a => a.MonitoringStation)
                .ThenInclude(m => m.Crop)
                .OrderByDescending(a => a.CreatedAt)
                .Take(count)
                .Select(a => new AlertResponseDto
                {
                    Id = a.Id,
                    Type = a.Type,
                    Severity = a.Severity,
                    Message = a.Message,
                    IsResolved = a.IsResolved,
                    CreatedAt = a.CreatedAt,
                    MonitoringStationId = a.MonitoringStationId,
                    StationName = a.MonitoringStation != null ? a.MonitoringStation.Name : "Unknown",
                    CropName = a.MonitoringStation != null && a.MonitoringStation.Crop != null
                        ? a.MonitoringStation.Crop.Name
                        : "Unknown"
                })
                .ToListAsync();
        }

        public async Task<bool> ResolveAlertAsync(long alertId, ResolveAlertDto dto)
        {
            var alert = await _context.Alerts.FindAsync(alertId);
            if (alert == null) return false;

            alert.IsResolved = true;
            _context.Alerts.Update(alert);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
