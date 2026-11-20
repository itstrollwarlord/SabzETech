namespace SabzETech.DTOs
{
    public class DashboardSummaryDto
    {
        public int TotalActiveAlerts { get; set; }
        public int TotalReadingsToday { get; set; }
        public double AverageSoilMoistureToday { get; set; }
        public double AverageAirTemperatureToday { get; set; }
        public string OverallFieldStatus { get; set; } = "Healthy";
    }
}