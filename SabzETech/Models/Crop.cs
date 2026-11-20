namespace SabzETech.Models
{
    public class Crop
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Variety { get; set; } = string.Empty;

        
        public double MinSoilMoisture { get; set; }
        public double MaxSoilMoisture { get; set; }

        public double MinPh { get; set; }
        public double MaxPh { get; set; }

        public double MinLight { get; set; }
        public double MaxLight { get; set; }

        public double MinHumidity { get; set; }
        public double MaxHumidity { get; set; }

        public double MinTemperature { get; set; }
        public double MaxTemperature { get; set; }

        public ICollection<MonitoringStation> MonitoringStations { get; set; } = new List<MonitoringStation>();
    }
}