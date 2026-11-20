
namespace SabzETech.DTOs
{
    public class CreateSensorReadingDto
    {
        public string DeviceCode { get; set; } = string.Empty;
        public double SoilMoisture { get; set; }
        public double PHlevel { get; set; }
        public double LightIntensity { get; set; }
        public double AirTemperature { get; set; }
        public double AirHumidity { get; set; }
    }
}