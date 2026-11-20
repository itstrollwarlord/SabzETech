namespace SabzETech.Models
{
    public class Alert
    {
        public long Id { get; set; }
        public string Type { get; set; } = string.Empty;       // "SensorThreshold" or "DiseaseDetection"
        public string Severity { get; set; } = string.Empty;   // "Info", "Warning", "Critical"
        public string Message { get; set; } = string.Empty;    // Detailed warning message
        public bool IsResolved { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Foreign Key to MonitoringStation
        public long MonitoringStationId { get; set; }
        public MonitoringStation MonitoringStation { get; set; } = null!;
    }
}