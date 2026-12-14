namespace SabzETech.Models;

public class ImageAnalysis
{
    public long Id { get; set; }
    public long MonitoringStationId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string DetectedDisease { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public string Recommendation { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;

    public MonitoringStation? MonitoringStation { get; set; }
}
