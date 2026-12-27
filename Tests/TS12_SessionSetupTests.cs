namespace Tests;
using Bunit;
using SeniorDesign.Components.Controls;
using SeniorDesign.Components.Controls.ViewModels;

// TS-12: The Observation page's session setup: sensor count, placing sensors on the body chart, and the
// Begin Session progress bar (Placement, Connect, Calibrate, Live). Connect and Calibrate are simulated here.
[Trait("Suite", "TS-12")]
public class TS12_SessionSetupTests : BunitContext
{
    private static SessionSetup StartedSetup(int count = 3)
    {
        var setup = new SessionSetup();
        setup.Begin();
        setup.SetSensorCount(count);
        return setup;
    }

    // TC-12.1 (Unit): Verify that nothing can be placed before Begin Session.
    [Fact]
    public void Placement_IsLockedUntilBegin()
    {
        var setup = new SessionSetup();
        setup.ToggleSpot("chest");
        setup.SetSensorCount(5);

        Assert.Empty(setup.Placed);
        Assert.Equal(SessionSetup.DefaultSensorCount, setup.SensorCount);
    }

    // TC-12.2 (Unit): Verify that exactly the chosen number of sensors can be placed, numbered in placement order.
    [Fact]
    public void Placement_StopsAtTheChosenCount()
    {
        var setup = StartedSetup(2);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        setup.ToggleSpot("pelvis");   // a third one is ignored

        Assert.True(setup.PlacementComplete);
        Assert.Equal(new[] { ("r-wrist", 1), ("chest", 2) }, setup.Placed.Select(p => (p.Spot.Id, p.Number)));
    }

    // TC-12.3 (Unit): Verify that removing a sensor renumbers the rest, and lowering the count drops the latest ones.
    [Fact]
    public void Placement_RemoveRenumbersAndLowerCountTrims()
    {
        var setup = StartedSetup(3);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        setup.ToggleSpot("pelvis");

        setup.ToggleSpot("r-wrist");   // remove sensor 1
        Assert.Equal(new[] { ("chest", 1), ("pelvis", 2) }, setup.Placed.Select(p => (p.Spot.Id, p.Number)));

        setup.SetSensorCount(1);
        Assert.Equal(new[] { "chest" }, setup.Placed.Select(p => p.Spot.Id));
    }

    // TC-12.4 (Unit): Verify that the sensor count is limited to 1-5.
    [Fact]
    public void SensorCount_IsClampedToOneThroughFive()
    {
        var setup = StartedSetup();
        setup.SetSensorCount(9);
        Assert.Equal(5, setup.SensorCount);
        setup.SetSensorCount(0);
        Assert.Equal(1, setup.SensorCount);
    }

    // TC-12.5 (Component): Verify that Next stays disabled until every sensor is placed, and clicking spots on
    // the body chart places them.
    [Fact]
    public void NextIsEnabledOnlyWhenAllSensorsArePlaced()
    {
        var setup = StartedSetup(2);
        var chart = Render<SensorPlacementPanel>(p => p.Add(x => x.Setup, setup));
        var panel = Render<SessionStartPanel>(p => p.Add(x => x.Setup, setup));

        Assert.True(Button(panel, "Next").HasAttribute("disabled"));

        chart.Find(".spot[aria-label='Right wrist']").Click();
        chart.Find(".spot[aria-label='Chest']").Click();

        panel.WaitForAssertion(() => Assert.False(Button(panel, "Next").HasAttribute("disabled")));
        Assert.Contains("2 of 2 placed", chart.Find(".placement-count").TextContent);
        Assert.Equal(2, chart.FindAll(".spot.placed").Count);
    }

    // TC-12.6 (Component): Verify the whole flow with simulated hardware: Begin, place, Next connects the camera
    // and every sensor, Calibrate leads to Start Recording, which goes Live with all four dots lit, and End
    // Session resets the dots.
    [Fact]
    public void FullFlow_BeginPlaceConnectCalibrateLiveEnd()
    {
        var setup = new SessionSetup();
        var panel = Render<SessionStartPanel>(p => p
            .Add(x => x.Setup, setup)
            .Add(x => x.CalibrationSeconds, 0)
            .Add(x => x.ConnectCamera, _ => Task.FromResult(true))
            .Add(x => x.ConnectSensor, (_, _) => Task.FromResult(true))
            .Add(x => x.StartRecording, _ => Task.FromResult(true)));
        var list = Render<SensorListPanel>(p => p.Add(x => x.Setup, setup));

        Button(panel, "Begin Session").Click();
        Assert.Equal(SetupStep.Placement, setup.Step);
        setup.SetSensorCount(2);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");

        Button(panel, "Next").Click();
        panel.WaitForAssertion(() => Assert.Equal(SetupStep.Calibrate, setup.Step));
        Assert.All(setup.Placed, p => Assert.Equal(SensorLinkState.Connected, p.Link));
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll(".sensor-link.connected").Count));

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

    // TC-12.7 (Component): Verify that a sensor that can't be found marks its row and the Connect step failed and offers Retry.
    [Fact]
    public void ConnectFailure_ShowsFailedSensorAndRetry()
    {
        var setup = StartedSetup(2);
        setup.ToggleSpot("r-wrist");
        setup.ToggleSpot("chest");
        var panel = Render<SessionStartPanel>(p => p
            .Add(x => x.Setup, setup)
            .Add(x => x.ConnectCamera, _ => Task.FromResult(true))
            .Add(x => x.ConnectSensor, (s, _) => Task.FromResult(s.Number != 2)));

        Button(panel, "Next").Click();

        panel.WaitForAssertion(() => Assert.Equal(StepStatus.Failed, setup.StatusOf(SetupStep.Connect)));
        Assert.Equal(SensorLinkState.Failed, setup.Placed[1].Link);
        Assert.NotNull(Button(panel, "Retry"));
        Assert.Single(panel.FindAll(".step.failed"));
    }

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<SessionStartPanel> panel, string text) =>
        panel.FindAll("button").First(b => b.TextContent.Trim() == text);
}
