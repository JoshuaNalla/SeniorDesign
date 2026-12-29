using System.ComponentModel.DataAnnotations;

namespace SeniorDesign.Data.Entities;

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
