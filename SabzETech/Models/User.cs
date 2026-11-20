namespace SabzETech.Models
{
    public class User
    {


        public long Id { get; set; }
        public string Fullname { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty; 
        public string Role { get; set; } = "User"; 
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool Isactive { get; set; } = true;

        public ICollection<MonitoringStation> MonitoringStations { get; set; } = new List<MonitoringStation>(); 
    }
}
