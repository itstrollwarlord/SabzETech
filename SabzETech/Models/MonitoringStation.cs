using System.Collections.Generic;

namespace SabzETech.Models
{
    public class MonitoringStation

    {
        public string StationCode;
        public string CropType;

        public long CropId { get; set; }
        public Crop Crop { get; set; } = null!;



        public long UserId { get; set; }
        public User User { get; set; } = null!;


        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;        

        public string region { get; set; } = string.Empty;  


        public ICollection<Device> Devices { get; set; } = new List<Device>();
        public ICollection<ImageAnalysis> ImageAnalyses { get; set; } = new List<ImageAnalysis>();
        public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    }
}
