namespace SeniorDesign.src.SensorCollection;

/// <summary>A fixed y-axis range for one sensor field, with the spacing between grid lines.</summary>
public sealed record AxisRange(double Min, double Max, double Step);

/// <summary>
/// Fixed plot ranges for each sensor field, so live plots don't rescale as values change.
/// </summary>
public static class SensorFieldRanges
{
    // Euler angles, in degrees.
    public static readonly AxisRange Angle = new(-180, 180, 90);
    public static readonly AxisRange PitchAngle = new(-90, 90, 45);

    // Free acceleration, in m/s². The Movella DOT accelerometer tops out at ±16 g (about ±157 m/s²).
    public static readonly AxisRange Acceleration = new(-160, 160, 40);

    private static readonly Dictionary<SensorPacketField, AxisRange> Ranges = new()
    {
        [SensorPacketField.Roll] = Angle,
        [SensorPacketField.Yaw] = Angle,
        [SensorPacketField.Pitch] = PitchAngle,
        [SensorPacketField.XAcceleration] = Acceleration,
        [SensorPacketField.YAcceleration] = Acceleration,
        [SensorPacketField.ZAcceleration] = Acceleration,
    };

    /// <summary>The fixed range for a field, or null for a field with no known range yet (the plot then auto-scales).</summary>
    public static AxisRange? For(SensorPacketField field) => Ranges.GetValueOrDefault(field);
}
