namespace Tests;
using SeniorDesign.src.SensorCollection;
using static SeniorDesign.src.SensorCollection.SensorPacketField;

// TS-8: Verifies that each live sensor plot uses a fixed y-axis range instead of rescaling to the data.
[Trait("Suite", "TS-8")]
public class TS8_PlotRangeTests
{
    // TC-8.1 (Unit): Verify that roll and yaw plots are fixed at -180 to 180 degrees, and pitch at -90 to 90.
    [Theory]
    [InlineData(Roll, -180, 180)]
    [InlineData(Yaw, -180, 180)]
    [InlineData(Pitch, -90, 90)]
    public void AnglePlots_HaveFixedDegreeRange(SensorPacketField field, double min, double max)
    {
        var range = SensorFieldRanges.For(field);
        Assert.NotNull(range);
        Assert.Equal(min, range.Min);
        Assert.Equal(max, range.Max);
    }

    // TC-8.2 (Unit): Verify that acceleration plots are fixed at -160 to 160 m/s², covering the sensor's ±16 g limit.
    [Theory]
    [InlineData(XAcceleration)]
    [InlineData(YAcceleration)]
    [InlineData(ZAcceleration)]
    public void AccelerationPlots_CoverSensorLimit(SensorPacketField field)
    {
        var range = SensorFieldRanges.For(field);
        Assert.NotNull(range);
        Assert.Equal(-160, range.Min);
        Assert.Equal(160, range.Max);
        Assert.True(range.Max >= 16 * 9.80665);
    }

    // TC-8.3 (Unit): Verify that every field the sensor sends today has a fixed range, so no plot rescales.
    [Fact]
    public void EveryTransmittedField_HasARange()
    {
        foreach (var field in new[] { Roll, Pitch, Yaw, XAcceleration, YAcceleration, ZAcceleration })
            Assert.NotNull(SensorFieldRanges.For(field));
    }

    // TC-8.4 (Unit): Verify that a field with no range yet returns null, so its plot falls back to auto-scaling.
    [Fact]
    public void FieldWithoutRange_AutoScales()
    {
        Assert.Null(SensorFieldRanges.For(XPosition));
    }

    // TC-8.5 (Unit): Verify that the enum's numbers don't change, since saved data may store them as numbers.
    [Fact]
    public void FieldNumbers_AreStable()
    {
        Assert.Equal(6, (int)XAcceleration);
        Assert.Equal(9, (int)Roll);
        Assert.Equal(11, (int)Yaw);
    }
}
