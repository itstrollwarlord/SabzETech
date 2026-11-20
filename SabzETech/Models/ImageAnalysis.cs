namespace SabzETech.Models
{
    public class ImageAnalysis
    {
        public long Id { get; set; }
        public string ImageUrl { get; set; } = string.Empty;       // File path or URL
        public string DetectedDisease { get; set; } = string.Empty; // e.g., "Leaf Blight", "Healthy"
        public double ConfidenceScore { get; set; }                // e.g., 0.95 (95%)
        public string Recommendation { get; set; } = string.Empty; // Treatment guidance
        public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

        // Foreign Key to MonitoringStation
        public long MonitoringStationId { get; set; }
        public MonitoringStation MonitoringStation { get; set; } = null!;
    }
}