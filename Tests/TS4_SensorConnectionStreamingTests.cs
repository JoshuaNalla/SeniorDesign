// NOT IMPLEMENTED TO TEST, WE OUGHTA GET THIS DONE SOON.
// Part of TC-4.2 (the angular velocity check) is commented out until SensorDataPacket has angular velocity.

namespace Tests;
using SeniorDesign.src.SensorCollection;
using SeniorDesign.src.SensorProcessing;
using SeniorDesign.src.SensorProcessing.XSens;

// TS-4: Verifies that the app connects to one to five sensors, streams their data continuously at the
// required rate, and converts each reading and its timestamp correctly.
//
// TC-4.1 to 4.5 need real Movella Dots and the Windows-only native SDK, so they are SKIPPED unless:
//   1. you're on Windows, and
//   2. the environment variable COURTSIDE_SENSORS=1 is set.
// How to run: switch on 1-5 Dots near the laptop, then
//   set COURTSIDE_SENSORS=1   (PowerShell: $env:COURTSIDE_SENSORS="1")
//   dotnet test --filter Suite=TS-4
// The connection scan alone takes about 20 s.

/// <summary>A [Fact] that only runs when sensor hardware is available.</summary>
public sealed class HardwareFactAttribute : FactAttribute
{
    public static bool Enabled =>
        OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("COURTSIDE_SENSORS") == "1";

    public HardwareFactAttribute()
    {
        if (!Enabled)
            Skip = "Needs Movella Dot sensors on Windows. Set COURTSIDE_SENSORS=1 to run.";
    }
}

/// <summary>Connects once for the whole suite (the scan is slow), and disconnects at the end.</summary>
public sealed class SensorFixture : IDisposable
{
    internal ISensorProcessor? Sensors { get; }
    public bool Connected { get; }

    public SensorFixture()
    {
        if (!HardwareFactAttribute.Enabled) return;   // never touch the native SDK when skipping
        Sensors = XSensSensorProcessor.Instance;
        Connected = Sensors.ConnectNearbySensorsAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        // Note: DisconnectSensorsAsync powers the sensors OFF.
        Sensors?.DisconnectSensorsAsync().GetAwaiter().GetResult();
    }
}

[Trait("Suite", "TS-4")]
public class TS4_SensorConnectionStreamingTests : IClassFixture<SensorFixture>
{
    private readonly SensorFixture _fx;
    public TS4_SensorConnectionStreamingTests(SensorFixture fx) => _fx = fx;

    // Streams for a while, stops, and returns what arrived. Reading after stopping avoids racing the SDK callback thread.
    private async Task<SensorDataPacket[]> StreamFor(TimeSpan duration)
    {
        var s = _fx.Sensors!;
        s.Packets.Clear();   // throw away anything left from an earlier test
        // Safer once ISensorProcessor.DrainPackets() is switched on: s.DrainPackets();
        Assert.True(await s.BeginDataLivestreamAsync(), "BeginDataLivestreamAsync returned false");
        await Task.Delay(duration);
        Assert.True(await s.EndDataLivestreamAsync(), "EndDataLivestreamAsync returned false");
        await Task.Delay(200);   // let in-flight callbacks land
        return s.Packets.ToArray();   // read after streaming stops, so the SDK isn't still writing
        // Safer once DrainPackets() is switched on: return s.DrainPackets().ToArray();
    }

    // TC-4.1 (Integration): Verify that the system connects to the Movella Dot sensors when they are switched
    // on and in range. (SF-1.1, SNF-IN-2.1)
    [HardwareFact]
    public void Connect_WithSensorsNearby_ReturnsTrue()
    {
        Assert.True(_fx.Connected, "No sensors connected. Are they on and in range?");
    }

    // TC-4.2 (Integration): Verify that every streamed sensor packet includes a sensor ID, both timestamps,
    // valid orientation and angular velocity. (SF-1.2)
    [HardwareFact]
    public async Task Stream_ProducesCompletePackets()
    {
        var packets = await StreamFor(TimeSpan.FromSeconds(3));

        Assert.NotEmpty(packets);
        Assert.All(packets, p =>
        {
            Assert.False(string.IsNullOrEmpty(p.SensorID));
            Assert.NotNull(p.SampleTime);
            Assert.NotNull(p.ArrivalTime);
            Assert.InRange(p.Roll, -180, 180);
            Assert.InRange(p.Pitch, -90, 90);
            Assert.InRange(p.Yaw, -180, 180);
            // Angular velocity check: switch on once SensorDataPacket has the AngularVelocity fields.
            //Assert.False(double.IsNaN(p.AngularVelocityX) || double.IsNaN(p.AngularVelocityY) || double.IsNaN(p.AngularVelocityZ));
        });
    }

    // TC-4.3 (Integration): Verify that streamed data comes from at least one and at most five distinct sensors. (SF-1.1)
    [HardwareFact]
    public async Task Stream_DataFromOneToFiveDistinctSensors()
    {
        var packets = await StreamFor(TimeSpan.FromSeconds(3));
        var ids = packets.Select(p => p.SensorID).Distinct().Count();
        Assert.InRange(ids, 1, 5);
    }

    // TC-4.4 (Integration): Verify that each sensor delivers at least 120 samples per second. (SNF-PR-2.1)
    [HardwareFact]
    public async Task Stream_EachSensorAtLeast120Hz()
    {
        var seconds = 5.0;
        var packets = await StreamFor(TimeSpan.FromSeconds(seconds));

        foreach (var g in packets.GroupBy(p => p.SensorID))
        {
            var hz = g.Count() / seconds;
            Assert.True(hz >= 120, $"Sensor {g.Key}: {hz:F0} Hz, need 120 or more");
        }
    }

    // TC-4.5 (Integration): Verify that each sensor's sample timestamps always increase. (DR-4)
    [HardwareFact]
    public async Task Stream_SampleTimesIncreasePerSensor()
    {
        var packets = await StreamFor(TimeSpan.FromSeconds(3));
        foreach (var g in packets.GroupBy(p => p.SensorID))
        {
            var times = g.Select(p => p.SampleTime!.Value).ToList();
            Assert.Equal(times.OrderBy(t => t), times);
        }
    }

    // TC-4.6 (Unit): Verify that a new sensor data packet starts with an empty sensor ID and no timestamps. (SF-1.2)
    // Plain [Fact]: needs no hardware, so it runs on every machine.
    [Fact]
    public void SensorDataPacket_Defaults_AreEmpty()
    {
        var p = new SensorDataPacket();
        Assert.Equal(string.Empty, p.SensorID);
        Assert.Null(p.SampleTime);
        Assert.Null(p.ArrivalTime);
    }
}
