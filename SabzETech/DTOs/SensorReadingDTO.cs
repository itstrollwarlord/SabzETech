using System;
using System.ComponentModel.DataAnnotations;

namespace SabzETech.DTOs
{
    public class SensorReadingDTO
    {
        public long Id { get; set; }

        [Required]
        [StringLength(64, MinimumLength = 1)]
        public string DeviceCode { get; set; } = string.Empty;

        [Required]
        [Range(0, 100)]
        public double? SoilMoisture { get; set; }

        [Required]
        [Range(0, 14)]
        public double? PHlevel { get; set; }

        [Required]
        [Range(0, 200000)]
        public double? LightIntensity { get; set; }

        [Required]
        [Range(-20, 60)]
        public double? AirTemperature { get; set; }

        [Required]
        [Range(0, 100)]
        public double? AirHumidity { get; set; }

        public DateTime? Timestamp { get; set; }
    }
}