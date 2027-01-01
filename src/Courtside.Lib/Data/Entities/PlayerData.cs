using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SeniorDesign.Data.Entities;

public class PlayerData
{
    [Key]
    public int Player_ID { get; set; }

    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
    public double Height { get; set; }
    public string Sex { get; set; } = string.Empty;

    [ForeignKey(nameof(Settings))]
    public int Settings_ID { get; set; }

    public SettingsData Settings { get; set; } = null!;
}
