namespace SabzETech.DTOs;

public class ImageAnalysisResponseDTO
{
    public long Id { get; set; }
    public long MonitoringStationId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string DetectedDisease { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }

    // New Botanical & Predictive Fields
    public string CommonName { get; set; } = string.Empty;
    public string ScientificName { get; set; } = string.Empty;
    public string CultivarOrVariety { get; set; } = string.Empty;
    public string PlantFamily { get; set; } = string.Empty;
    public string NativeHabitatAndCare { get; set; } = string.Empty;
    public string TrajectoryForecast { get; set; } = string.Empty;
    public string ExpertVerificationDisclaimer { get; set; } = string.Empty;

    public string Recommendation { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; }
    public bool AlertTriggered { get; set; }
}