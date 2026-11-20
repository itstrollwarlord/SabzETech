namespace SabzETech.DTOs
{
    public class SensorReadingResponseDto
    {
        public long Id { get; set; }
        public string DeviceCode { get; set; } = string.Empty;
        public double SoilMoisture { get; set; }
        public double PHLevel { get; set; }
        public double LightIntensity { get; set; }
        public double AirTemperature { get; set; }
        public double AirHumidity { get; set; }
        public DateTime Timestamp { get; set; }
    }
}