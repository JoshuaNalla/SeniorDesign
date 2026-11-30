
using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.IO;

namespace SeniorDesign.ORM;

// Database context connecting the application to SQLite.
// Each DbSet represents a table in the database.
public class SeniorDesignContext : DbContext
{
    public DbSet<PlayerData> Players { get; set; }
    public DbSet<SessionData> Sessions { get; set; }
    public DbSet<MotionData> Motions { get; set; }
    public DbSet<ThresholdData> Thresholds { get; set; }
    public DbSet<SensorFileData> SensorFiles { get; set; }
    public DbSet<VideoFileData> VideoFiles { get; set; }
    public DbSet<SettingsData> UserSettings { get; set; }

    public string DbPath { get; }

    public SeniorDesignContext()
    {
        var folder = Environment.SpecialFolder.LocalApplicationData;
        var path = Environment.GetFolderPath(folder);

        DbPath = Path.Join(path, "Database.db");
    }

    protected override void OnConfiguring(
        DbContextOptionsBuilder options)
    {
        options.UseSqlite($"Data Source={DbPath}");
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


// Player data model
public class PlayerData
{
    [Key]
    public int Player_ID { get; set; }

    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
    public double Height { get; set; }
    public string Sex { get; set; } = string.Empty;

    // Foreign key
    [ForeignKey(nameof(Settings))]
    public int Settings_ID { get; set; }

    // Navigation property
    public SettingsData Settings { get; set; } = null!;
}


// Session data model
public class SessionData
{
    [Key]
    public int Session_ID { get; set; }

    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Duration_s { get; set; }
    public DateTime Date { get; set; }

    // Foreign keys
    [ForeignKey(nameof(Threshold))]
    public int Threshold_ID { get; set; }

    [ForeignKey(nameof(Player))]
    public int Player_ID { get; set; }

    // Navigation properties
    public ThresholdData Threshold { get; set; } = null!;
    public PlayerData Player { get; set; } = null!;
}


// Motion data model
public class MotionData
{
    [Key]
    public int Motion_ID { get; set; }

    public double IncomingBallSpeed_m_s { get; set; }
    public double OutgoingBallSpeed_m_s { get; set; }

    // Foreign key
    [ForeignKey(nameof(Session))]
    public int Session_ID { get; set; }

    // Navigation property
    public SessionData Session { get; set; } = null!;
}


// Threshold data model
public class ThresholdData
{
    [Key]
    public int Threshold_ID { get; set; }

    public double XPositionCap { get; set; }
    public double YPositionCap { get; set; }
    public double ZPositionCap { get; set; }

    public double XVelocityCap { get; set; }
    public double YVelocityCap { get; set; }
    public double ZVelocityCap { get; set; }

    public double XAccelerationCap { get; set; }
    public double YAccelerationCap { get; set; }
    public double ZAccelerationCap { get; set; }
}


// Sensor file data model
public class SensorFileData
{
    [Key]
    public int File_ID { get; set; }

    public string FilePath { get; set; } = string.Empty;
    public double Size_KB { get; set; }
    public string FileType { get; set; } = string.Empty;

    // Foreign key
    [ForeignKey(nameof(Motion))]
    public int Motion_ID { get; set; }

    // Navigation property
    public MotionData Motion { get; set; } = null!;
}


// Video file data model
public class VideoFileData
{
    [Key]
    public int File_ID { get; set; }

    public double Length_s { get; set; }
    public int resolutionWidth { get; set; }
    public int resolutionHeight { get; set; }
    public double FrameRate { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public double Size_KB { get; set; }
    public string FileType { get; set; } = string.Empty;

    // Foreign key
    [ForeignKey(nameof(Motion))]
    public int Motion_ID { get; set; }

    // Navigation property
    public MotionData Motion { get; set; } = null!;
}


// Settings data model
public class SettingsData
{
    [Key]
    public int Setting_ID { get; set; }

    public string BeepStyle { get; set; } = string.Empty;
    public string UnitSystem { get; set; } = string.Empty;
}
