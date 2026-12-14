using SabzETech.DTOs;

namespace SabzETech.Services;

public interface IImageAnalysisService
{
    Task<ImageAnalysisResponseDTO> AnalyzeLeafImageAsync(long monitoringStationId, IFormFile image);
    Task<IEnumerable<ImageAnalysisResponseDTO>> GetStationHistoryAsync(long monitoringStationId);
}