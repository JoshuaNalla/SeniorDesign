namespace Tests;
using Bunit;
using SeniorDesign.Components.Controls;
using SeniorDesign.Components.Controls.ViewModels;

// TS-12: The Observation page's session setup: the Begin Session progress bar (Connect, Placement, Calibrate,
// Live), where the sensors that connect decide how many there are, and placing them on the body chart.
// The camera and sensors are simulated here.
[Trait("Suite", "TS-12")]
public class TS12_SessionSetupTests : BunitContext
{
    // A setup past Connect with this many sensors found, ready to place them.
    private static SessionSetup PlacingSetup(int connected = 3)
    {
        var setup = new SessionSetup();
        setup.Begin();
        setup.SetConnectedSensors(connected);
        setup.CompleteStep();   // Connect done, now on Placement
        return setup;
    }

    // TC-12.1 (Unit): Verify that nothing can be placed, and no count set, before Begin Session.
    [Fact]
    public void Placement_IsLockedUntilBegin()
    {
        var setup = new SessionSetup();
        setup.ToggleSpot("chest");
        setup.SetConnectedSensors(5);

        Assert.Empty(setup.Placed);
        Assert.Equal(0, setup.SensorCount);
    }

    // TC-12.2 (Unit): Verify that exactly as many sensors as connected can be placed, numbered in placement order.
    [Fact]
    public void Placement_StopsAtTheConnectedCount()
    {
        var setup = PlacingSetup(2);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        setup.ToggleSpot("pelvis");   // a third one is ignored

        Assert.True(setup.PlacementComplete);
        Assert.Equal(new[] { ("r-wrist", 1), ("chest", 2) }, setup.Placed.Select(p => (p.Spot.Id, p.Number)));
    }

    // TC-12.3 (Unit): Verify that removing a sensor renumbers the rest, and a rescan that finds fewer sensors
    // drops the latest placements when Connect completes.
    [Fact]
    public void Placement_RemoveRenumbersAndFewerSensorsTrims()
    {
        var setup = PlacingSetup(3);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        setup.ToggleSpot("pelvis");

        setup.ToggleSpot("r-wrist");   // remove sensor 1
        Assert.Equal(new[] { ("chest", 1), ("pelvis", 2) }, setup.Placed.Select(p => (p.Spot.Id, p.Number)));

        setup.BackToConnect();
        setup.SetConnectedSensors(1);
        Assert.Equal(2, setup.Placed.Count);   // not trimmed while the scan may still find more
        setup.CompleteStep();
        Assert.Equal(new[] { "chest" }, setup.Placed.Select(p => p.Spot.Id));
    }

    // TC-12.4 (Unit): Verify that the connected count is limited to 0-5, and only set on the Connect step.
    [Fact]
    public void SensorCount_IsClampedAndOnlySetWhileConnecting()
    {
        var setup = new SessionSetup();
        setup.Begin();
        setup.SetConnectedSensors(9);
        Assert.Equal(5, setup.SensorCount);
        setup.SetConnectedSensors(-1);
        Assert.Equal(0, setup.SensorCount);

        setup.SetConnectedSensors(2);
        setup.CompleteStep();          // on Placement now
        setup.SetConnectedSensors(4);  // ignored
        Assert.Equal(2, setup.SensorCount);
    }

    // TC-12.5 (Component): Verify that Next stays disabled until every connected sensor is placed, clicking spots
    // on the body chart places them, and the page offers no way to choose the count.
    [Fact]
    public void NextIsEnabledOnlyWhenAllSensorsArePlaced()
    {
        var setup = PlacingSetup(2);
        var chart = Render<SensorPlacementPanel>(p => p.Add(x => x.Setup, setup));
        var panel = Render<SessionStartPanel>(p => p.Add(x => x.Setup, setup));

        Assert.Empty(chart.FindAll("select"));
        Assert.True(Button(panel, "Next").HasAttribute("disabled"));

        chart.Find(".spot[aria-label='Right wrist']").Click();
        chart.Find(".spot[aria-label='Chest']").Click();

        panel.WaitForAssertion(() => Assert.False(Button(panel, "Next").HasAttribute("disabled")));
        Assert.Contains("2 of 2 placed", chart.Find(".placement-count").TextContent);
        Assert.Equal(2, chart.FindAll(".spot.placed").Count);
    }

    // TC-12.6 (Component): Verify the whole flow with simulated hardware: Begin connects the camera and finds the
    // sensors, the list shows one row per sensor found, placing them all enables Next, Calibrate leads to Start
    // Recording, which goes Live with all four dots lit, and End Session resets the dots.
    [Fact]
    public void FullFlow_BeginConnectPlaceCalibrateLiveEnd()
    {
        var setup = new SessionSetup();
        var panel = Render<SessionStartPanel>(p => p
            .Add(x => x.Setup, setup)
            .Add(x => x.CalibrationSeconds, 0)
            .Add(x => x.ConnectCamera, _ => Task.FromResult(true))
            .Add(x => x.ConnectSensors, _ => Task.FromResult(2))
            .Add(x => x.StartRecording, _ => Task.FromResult(true)));
        var list = Render<SensorListPanel>(p => p.Add(x => x.Setup, setup));

        Button(panel, "Begin Session").Click();
        panel.WaitForAssertion(() => Assert.Equal(SetupStep.Placement, setup.Step));
        Assert.Equal(2, setup.SensorCount);
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll(".sensor-row").Count));
        Assert.Equal(2, list.FindAll(".sensor-spot.unplaced").Count);

        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        list.WaitForAssertion(() => Assert.Empty(list.FindAll(".sensor-spot.unplaced")));

        Button(panel, "Next").Click();
        Assert.Equal(SetupStep.Calibrate, setup.Step);

        Button(panel, "Calibrate").Click();
        panel.WaitForAssertion(() => Assert.True(setup.IsReadyToRecord));
        Assert.False(setup.IsLive);   // calibrated, but not live until Start Recording
        Assert.Equal(3, panel.FindAll(".step.on").Count);

        Button(panel, "Start Recording").Click();
        panel.WaitForAssertion(() => Assert.True(setup.IsLive));
        Assert.Equal(4, panel.FindAll(".step.on").Count);

        Button(panel, "End Session").Click();
        Assert.False(setup.IsStarted);
        Assert.Empty(panel.FindAll(".step.on"));
        Assert.Equal(2, setup.Placed.Count);   // placements are kept for next time
    }

    // TC-12.7 (Component): Verify that finding no sensors fails the Connect step and offers Retry, and that
    // Retry scans again and moves on once sensors are found.
    [Fact]
    public void NoSensorsFound_FailsConnectAndRetryScansAgain()
    {
        var setup = new SessionSetup();
        var found = 0;
        var panel = Render<SessionStartPanel>(p => p
            .Add(x => x.Setup, setup)
            .Add(x => x.ConnectCamera, _ => Task.FromResult(true))
            .Add(x => x.ConnectSensors, _ => Task.FromResult(found)));

        Button(panel, "Begin Session").Click();

        panel.WaitForAssertion(() => Assert.Equal(StepStatus.Failed, setup.StatusOf(SetupStep.Connect)));
        Assert.Single(panel.FindAll(".step.failed"));

        found = 3;
        Button(panel, "Retry").Click();
        panel.WaitForAssertion(() => Assert.Equal(SetupStep.Placement, setup.Step));
        Assert.Equal(3, setup.SensorCount);
    }

    // TC-12.8 (Component): Verify that Scan Again on the Placement step goes back to Connect and uses the new count.
    [Fact]
    public void ScanAgain_UpdatesTheSensorCount()
    {
        var setup = new SessionSetup();
        var found = 2;
        var panel = Render<SessionStartPanel>(p => p
            .Add(x => x.Setup, setup)
            .Add(x => x.ConnectCamera, _ => Task.FromResult(true))
            .Add(x => x.ConnectSensors, _ => Task.FromResult(found)));

        Button(panel, "Begin Session").Click();
        panel.WaitForAssertion(() => Assert.Equal(2, setup.SensorCount));

        found = 4;
        Button(panel, "Scan Again").Click();
        panel.WaitForAssertion(() => Assert.Equal(SetupStep.Placement, setup.Step));
        Assert.Equal(4, setup.SensorCount);
    }

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<SessionStartPanel> panel, string text) =>
        panel.FindAll("button").First(b => b.TextContent.Trim() == text);
}
