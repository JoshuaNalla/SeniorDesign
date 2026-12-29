namespace Tests;
using System.Reflection;
using BlazorBootstrap;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using SeniorDesign.Components.Layout;
using SeniorDesign.Components.Pages;
using SeniorDesign.Sensors;
using SeniorDesign.Services;

// TS-5: Verifies that the app opens in Observation mode and switches between Observation and Coaching.
// bUnit renders the Blazor components in memory; no app window or browser needed.
[Trait("Suite", "TS-5")]
public class TS5_UITests : BunitContext
{
    public TS5_UITests()
    {
        // ThemeSwitcher (Blazor.Bootstrap) needs JS. Replace it with an empty stub so NavMenu can render.
        ComponentFactories.AddStub<ThemeSwitcher>();

        // Observation hosts the RecordingPanel and sensor controls.
        Services.AddSingleton<ISensorProcessor, FakeSensorProcessor>();
        Services.AddSingleton<SensorPlotService>();
        Services.AddSingleton(new SeniorDesign.VideoCollection.RecordingSession(
            new SeniorDesign.VideoCollection.FakeCameraController("unused.mp4"),
            new SeniorDesign.VideoCollection.VideoStorage(Path.GetTempPath())));
    }

    private static string? RouteOf<T>() => typeof(T).GetCustomAttribute<RouteAttribute>()?.Template;

    // TC-5.1 (Unit): Verify that the system opens in Observation mode on launch. (SF-2.3)
    [Fact]
    public void ObservationPage_IsTheRootRoute()
    {
        Assert.Equal("/", RouteOf<Observation>());
    }

    // TC-5.2 (Unit): Verify that the Coaching and Data pages each have their own route. (SF-2.1)
    [Fact]
    public void CoachingAndDataPages_HaveRoutes()
    {
        Assert.Equal("/coaching", RouteOf<Coaching>());
        Assert.Equal("/data", RouteOf<Data>());
    }

    // TC-5.3 (Unit): Verify that the Observation and Coaching pages show the camera, sensor placement and
    // session action panels. (SF-2.1)
    [Fact]
    public void ModePages_RenderCameraAndSensorPanels()
    {
        foreach (var page in new[] { Render<Observation>().Markup, Render<Coaching>().Markup })
        {
            Assert.Contains("card camera", page);
            Assert.Contains("card sensor-placement", page);
            Assert.Contains("card session-actions", page);
        }
    }

    // TC-5.4 (Unit): Verify that switching from Observation to Coaching mode, and back again, changes the
    // selected mode each time. (SF-2.2)
    [Fact]
    public void NavMenu_SwitchToCoachingAndBack_ChangesSelectedMode()
    {
        var cut = Render<NavMenu>();
        var nav = Services.GetRequiredService<NavigationManager>();
        var observation = "a.nav-link[href='']";
        var coaching = "a.nav-link[href='coaching']";

        // On launch: Observation selected.
        Assert.Contains("active", cut.Find(observation).ClassList);
        Assert.DoesNotContain("active", cut.Find(coaching).ClassList);

        // Switch to Coaching.
        nav.NavigateTo("coaching");
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("active", cut.Find(coaching).ClassList);
            Assert.DoesNotContain("active", cut.Find(observation).ClassList);
        });

        // Switch back to Observation.
        nav.NavigateTo("");
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("active", cut.Find(observation).ClassList);
            Assert.DoesNotContain("active", cut.Find(coaching).ClassList);
        });
    }

    // TC-5.5 (Unit): Verify Observation page includes sensor connect button, connected count,
    // 5-sensor selector dropdown, all 6 graph options, and keeps the original 10-card layout.
    [Fact]
    public void ObservationPage_HasSensorControlsDropdownsAndOriginalCards()
    {
        var cut = Render<Observation>();

        Assert.Equal(9, cut.FindAll(".observation-grid > .card").Count);
        Assert.NotNull(cut.Find(".card.session .sensor-connect-btn"));
        Assert.Contains("0 / 5", cut.Find(".card.session .sensor-count").TextContent);

        var sensorOptions = cut.FindAll(".card.session select.sensor-select option");
        Assert.Equal(5, sensorOptions.Count);

        var graphOptions = cut.FindAll(".card.session select.graph-select option")
            .Select(o => o.GetAttribute("value"))
            .ToArray();
        Assert.Equal(
            new[] { "Roll", "Pitch", "Yaw", "XAcceleration", "YAcceleration", "ZAcceleration" },
            graphOptions);
    }
}
