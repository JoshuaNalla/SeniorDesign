using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SeniorDesign.Data.Entities;

public class SessionData
{
    [Key]
    public int Session_ID { get; set; }

    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Duration_s { get; set; }
    public DateTime Date { get; set; }

    [ForeignKey(nameof(Threshold))]
    public int Threshold_ID { get; set; }

    [ForeignKey(nameof(Player))]
    public int Player_ID { get; set; }

    public ThresholdData Threshold { get; set; } = null!;
    public PlayerData Player { get; set; } = null!;
}
