using Microsoft.EntityFrameworkCore;
using SabzETech.Models;

namespace SabzETech.Data
{
    public class ApplicationDbContext : DbContext
    {
        // Constructor passing configuration options (like connection string) to base DbContext
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // This DbSet represents your SQL table 'SensorReadings'
        public DbSet<MonitoringStation> MonitoringStations { get; set; }    
        public DbSet<Device> Devices { get; set; }
        public DbSet<SensorReading> SensorReadings { get; set; }

        public DbSet<User> Users { get; set; }

        public DbSet<Crop> Crops { get; set; }  

        public DbSet<ImageAnalysis> ImageAnalysis { get; set; }

        public DbSet<Alert> Alerts { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<SensorReading>()
                .HasOne(s => s.Device)
                .WithMany(d => d.SensorReadings)
                .HasForeignKey(s => s.DeviceId)
                .IsRequired();



            modelBuilder.Entity<Device>()
                .HasOne(d => d.MonitoringStation)
                .WithMany(m => m.Devices)
                .HasForeignKey(d => d.MonitoringStationId)
                .IsRequired();


            modelBuilder.Entity<MonitoringStation>()
    .HasOne(m => m.User)
    .WithMany(u => u.MonitoringStations)
    .HasForeignKey(m => m.UserId)
    .IsRequired();

            modelBuilder.Entity<MonitoringStation>()
                .HasOne(m => m.Crop)
                .WithMany(c => c.MonitoringStations)
                .HasForeignKey(m => m.CropId)
                .OnDelete(DeleteBehavior.Restrict);


            modelBuilder.Entity<ImageAnalysis>()
                .HasOne(i => i.MonitoringStation)
                .WithMany(m => m.ImageAnalyses)
                .HasForeignKey(i => i.MonitoringStationId)
                .OnDelete(DeleteBehavior.Cascade);

            
            modelBuilder.Entity<Alert>()
                .HasOne(a => a.MonitoringStation)
                .WithMany(m => m.Alerts)
                .HasForeignKey(a => a.MonitoringStationId)
                .OnDelete(DeleteBehavior.Cascade);


        }



    }
}


