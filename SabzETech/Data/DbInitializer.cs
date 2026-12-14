using System;
using System.Linq;
using SabzETech.Models;

namespace SabzETech.Data
{
    public static class DbInitializer
    {
        public static void Seed(ApplicationDbContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.Devices.Any(d => d.DeviceCode == "ESP32-FIELD-01"))
            {
                return;
            }

            var user = context.Users.FirstOrDefault() ?? new User
            {
                Fullname = "Default Farm Admin",
                Email = "admin@sabzetech.local",
                PasswordHash = "SEEDED_PLACEHOLDER_HASH",
                PhoneNumber = "0000000000",
                Role = "Admin",
                CreatedAt = DateTime.UtcNow,
                Isactive = true
            };

            if (user.Id == 0)
            {
                context.Users.Add(user);
                context.SaveChanges();
            }

            // Placeholder thresholds — verify with an agronomist before production deployment.
            var crop = context.Crops.FirstOrDefault() ?? new Crop
            {
                Name = "Tomato",
                Variety = "Roma",
                MinSoilMoisture = 35.0,
                MaxSoilMoisture = 75.0,
                MinPh = 5.8,
                MaxPh = 6.8,
                MinLight = 10000.0,
                MaxLight = 80000.0,
                MinHumidity = 50.0,
                MaxHumidity = 80.0,
                MinTemperature = 18.0,
                MaxTemperature = 30.0
            };

            if (crop.Id == 0)
            {
                context.Crops.Add(crop);
                context.SaveChanges();
            }

            var station = context.MonitoringStations.FirstOrDefault() ?? new MonitoringStation
            {
                StationCode = "STN-01",
                Name = "Field Station 01",
                Location = "Main Plot",
                region = "Peshawar",
                CropId = crop.Id,
                UserId = user.Id
            };

            if (station.Id == 0)
            {
                context.MonitoringStations.Add(station);
                context.SaveChanges();
            }

            context.Devices.Add(new Device
            {
                DeviceCode = "ESP32-FIELD-01",
                MonitoringStationId = station.Id
            });

            context.SaveChanges();
        }
    }
}