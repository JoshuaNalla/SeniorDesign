using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data;

public class SeniorDesignContext : DbContext
{
    public static string DefaultDbPath => Path.Join(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Database.db");

    public DbSet<PlayerData> Players { get; set; } = null!;
    public DbSet<SessionData> Sessions { get; set; } = null!;
    public DbSet<MotionData> Motions { get; set; } = null!;
    public DbSet<ThresholdData> Thresholds { get; set; } = null!;
    public DbSet<SensorFileData> SensorFiles { get; set; } = null!;
    public DbSet<VideoFileData> VideoFiles { get; set; } = null!;
    public DbSet<SettingsData> UserSettings { get; set; } = null!;

    public SeniorDesignContext()
    {
    }

    public SeniorDesignContext(DbContextOptions<SeniorDesignContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
            options.UseSqlite($"Data Source={DefaultDbPath}");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlayerData>()
            .HasOne(p => p.Settings)
            .WithMany()
            .HasForeignKey(p => p.Settings_ID)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SessionData>()
            .HasOne(s => s.Threshold)
            .WithMany()
            .HasForeignKey(s => s.Threshold_ID)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
