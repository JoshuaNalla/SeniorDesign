using System.ComponentModel.DataAnnotations;

namespace SeniorDesign.Data.Entities;

public class SettingsData
{
    [Key]
    public int Setting_ID { get; set; }

    public string BeepStyle { get; set; } = string.Empty;
    public string UnitSystem { get; set; } = string.Empty;
}
