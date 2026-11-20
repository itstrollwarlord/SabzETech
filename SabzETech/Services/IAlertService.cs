using SabzETech.DTOs;

namespace SabzETech.Services
{
    public interface IAlertService
    {
        Task<IEnumerable<AlertResponseDto>> GetActiveAlertsAsync();
        Task<IEnumerable<AlertResponseDto>> GetAlertHistoryAsync(int count = 50);
        Task<bool> ResolveAlertAsync(long alertId, ResolveAlertDto dto);
    }
}