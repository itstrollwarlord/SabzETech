using System;
using System.Collections.Generic;

namespace SabzETech.Models
{
    public class Device
    {
        public long Id { get; set; }
        public string DeviceCode { get; set; } = string.Empty;

        public long MonitoringStationId { get; set; }
        public MonitoringStation MonitoringStation { get; set; } = null!;

        public ICollection<SensorReading> SensorReadings { get; set; } = new List<SensorReading>();
    }

    public class SensorReading
    {
        public long Id { get; set; }

        public long DeviceId { get; set; }
        public Device Device { get; set; } = null!;

        public double SoilMoisture { get; set; }
        public double PHlevel { get; set; }
        public double LightIntensity { get; set; }
        public double AirTemperature { get; set; }
        public double AirHumidity { get; set; }

        public DateTime Timestamp { get; set; }
        public DateTime ReceivedAtUtc { get; set; }
    }
}