namespace SabzETech.DTOs
{
    // DTO returned when fetching alerts for dashboards/mobile apps
    public class AlertResponseDto
    {
        public long Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public bool IsResolved { get; set; }
        public DateTime CreatedAt { get; set; }
        public long MonitoringStationId { get; set; }
        public string StationName { get; set; } = string.Empty;
        public string CropName { get; set; } = string.Empty;
    }

    // DTO passed when resolving an alert
    public class ResolveAlertDto
    {
        public string? ResolutionNotes { get; set; }
    }
}
