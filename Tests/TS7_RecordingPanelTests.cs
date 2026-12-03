namespace Tests;
using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using SeniorDesign.Components.Controls;
using SeniorDesign.src.VideoCollection;
using static Tests.CameraTestHelpers;

// TS-7: Verifies the recording controls on the Observation page: Start begins recording and shows a timer,
// Stop is only enabled while recording, and the finished clip is saved and shown below the buttons.
[Trait("Suite", "TS-7")]
public class TS7_RecordingPanelTests : BunitContext, IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("courtside-ts7-").FullName;
    private readonly string _sampleClip;
    private readonly FakeCameraController _camera;
    private readonly RecordingSession _session;

    public TS7_RecordingPanelTests()
    {
        _sampleClip = System.IO.Path.Combine(_dir, "sample.mp4");
        File.WriteAllBytes(_sampleClip, new byte[] { 1, 2, 3, 4 });
        _camera = new FakeCameraController(_sampleClip);
        _session = new RecordingSession(_camera, new VideoStorage(System.IO.Path.Combine(_dir, "Videos"), "https://videos.test/"));
        Services.AddSingleton(_session);
    }

    void IDisposable.Dispose()
    {
        base.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    // TC-7.1 (Unit): Verify that before recording, Start is enabled, Stop is disabled, and no timer or video is shown.
    [Fact]
    public void Initially_StartEnabled_StopDisabled_NoTimerOrVideo()
    {
        var cut = Render<RecordingPanel>();

        Assert.False(cut.Find(".start-btn").HasAttribute("disabled"));
        Assert.True(cut.Find(".stop-btn").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll(".rec-timer"));
        Assert.Empty(cut.FindAll("video"));
    }

    // TC-7.2 (Unit): Verify that clicking Start begins recording, shows the timer next to Start,
    // disables Start and enables Stop.
    [Fact]
    public void ClickStart_StartsRecording_ShowsTimer_EnablesStop()
    {
        var cut = Render<RecordingPanel>();
        cut.Find(".start-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.True(_camera.IsRecording);
            Assert.Contains("00:0", cut.Find(".start-row .rec-timer").TextContent);
            Assert.True(cut.Find(".start-btn").HasAttribute("disabled"));
            Assert.False(cut.Find(".stop-btn").HasAttribute("disabled"));
        });
    }

    // TC-7.3 (Unit): Verify that clicking Stop ends recording, hides the timer, saves the clip locally and
    // shows it in a video player below the buttons.
    [Fact]
    public void ClickStop_SavesClip_AndShowsVideo()
    {
        var cut = Render<RecordingPanel>();
        cut.Find(".start-btn").Click();
        cut.WaitForState(() => _session.State == RecordingState.Recording);
        cut.Find(".stop-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.False(_camera.IsRecording);
            Assert.Empty(cut.FindAll(".rec-timer"));
            Assert.True(cut.Find(".stop-btn").HasAttribute("disabled"));
            Assert.False(cut.Find(".start-btn").HasAttribute("disabled"));

            var video = cut.Find(".recording-video video");
            Assert.StartsWith("https://videos.test/", video.GetAttribute("src"));
            Assert.EndsWith("GOPR0001.MP4", video.GetAttribute("src"));
        });
        Assert.Equal(File.ReadAllBytes(_sampleClip), File.ReadAllBytes(_session.SavedFilePath!));
    }

    // TC-7.4 (Unit): Verify that a second recording replaces the shown video with the new clip.
    [Fact]
    public async Task SecondRecording_ShowsTheNewClip()
    {
        await _session.StartAsync();
        await _session.StopAsync();
        await _session.StartAsync();
        await _session.StopAsync();

        var cut = Render<RecordingPanel>();
        Assert.EndsWith("GOPR0002.MP4", cut.Find(".recording-video video").GetAttribute("src"));
    }

    // TC-7.5 (Unit): Verify that when the camera refuses to start, the panel shows an error and stays ready to retry.
    [Fact]
    public void StartFails_ShowsError_AndStaysStartable()
    {
        var (gopro, _) = Make(respond: Always(HttpStatusCode.ServiceUnavailable));
        Services.AddSingleton(new RecordingSession(gopro, new VideoStorage(_dir)));
        var cut = Render<RecordingPanel>();

        cut.Find(".start-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Could not start recording", cut.Find(".rec-error").TextContent);
            Assert.False(cut.Find(".start-btn").HasAttribute("disabled"));
            Assert.True(cut.Find(".stop-btn").HasAttribute("disabled"));
        });
    }

    // TC-7.6 (Unit): Verify that the timer shows minutes and seconds, and hours once past one hour.
    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(75, "01:15")]
    [InlineData(3725, "1:02:05")]
    public void Timer_FormatsElapsedTime(int seconds, string expected)
    {
        Assert.Equal(expected, RecordingPanel.FormatElapsed(TimeSpan.FromSeconds(seconds)));
    }
}
