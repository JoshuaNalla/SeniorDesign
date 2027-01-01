namespace Tests;
using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using SeniorDesign.Components.Controls;
using SeniorDesign.Components.Pages;
using SeniorDesign.Sensors;
using SeniorDesign.Services;
using SeniorDesign.VideoCollection;
using static Tests.CameraTestHelpers;

// TS-7: Verifies the recording controls and camera playback on the Observation page: Start begins recording
// and shows a timer, Stop is only enabled while recording, transient 503 busy responses are retried,
// metadata is persisted via IRecordedVideoStore, and the finished clip is shown in the camera card.
[Trait("Suite", "TS-7")]
public class TS7_RecordingPanelTests : BunitContext, IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("courtside-ts7-").FullName;
    private readonly string _sampleClip;
    private readonly FakeCameraController _camera;
    private readonly InMemoryVideoStore _videoStore = new();
    private readonly RecordingSession _session;

    public TS7_RecordingPanelTests()
    {
        _sampleClip = System.IO.Path.Combine(_dir, "sample.mp4");
        File.WriteAllBytes(_sampleClip, new byte[] { 1, 2, 3, 4 });
        _camera = new FakeCameraController(_sampleClip);
        _session = new RecordingSession(
            _camera,
            new VideoStorage(System.IO.Path.Combine(_dir, "Videos"), "https://videos.test/"),
            videoStore: _videoStore);
        Services.AddSingleton<ISensorProcessor, FakeSensorProcessor>();
        Services.AddSingleton<SensorPlotService>();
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
        // The recording panel is no longer on the Observation page (Begin Session replaces it), so its buttons
        // are checked on the panel itself and the camera card on the page.
        var panel = Render<RecordingPanel>();
        var page = Render<Observation>();

        Assert.False(panel.Find(".start-btn").HasAttribute("disabled"));
        Assert.True(panel.Find(".stop-btn").HasAttribute("disabled"));
        Assert.Empty(panel.FindAll(".rec-timer"));
        Assert.Empty(page.FindAll(".card.camera video"));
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
    // to the database store, and shows it in the camera card on the Observation page.
    [Fact]
    public void ClickStop_SavesClip_AndShowsVideoInCameraCard()
    {
        var panel = Render<RecordingPanel>();
        var page = Render<Observation>();
        panel.Find(".start-btn").Click();
        panel.WaitForState(() => _session.State == RecordingState.Recording);
        panel.Find(".stop-btn").Click();

        page.WaitForAssertion(() =>
        {
            Assert.False(_camera.IsRecording);
            Assert.Empty(panel.FindAll(".rec-timer"));
            Assert.True(panel.Find(".stop-btn").HasAttribute("disabled"));
            Assert.False(panel.Find(".start-btn").HasAttribute("disabled"));

            var video = page.Find(".card.camera video");
            Assert.StartsWith("https://videos.test/", video.GetAttribute("src"));
            Assert.EndsWith("GOPR0001.MP4", video.GetAttribute("src"));
        });
        Assert.Equal(File.ReadAllBytes(_sampleClip), File.ReadAllBytes(_session.SavedFilePath!));
        Assert.Single(_videoStore.Saved);
        Assert.Equal(_session.SavedFilePath, _videoStore.Saved[0].FilePath);
    }

    // TC-7.4 (Unit): Verify that a second recording replaces the shown video with the new clip.
    [Fact]
    public async Task SecondRecording_ShowsTheNewClip()
    {
        await _session.StartAsync();
        await _session.StopAsync();
        await _session.StartAsync();
        await _session.StopAsync();

        var cut = Render<Observation>();
        Assert.EndsWith("GOPR0002.MP4", cut.Find(".card.camera video").GetAttribute("src"));
        Assert.Equal(2, _videoStore.Saved.Count);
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

    // TC-7.7 (Unit): Verify that transient 503 Service Unavailable responses after stopping recording
    // (while the GoPro finalizes the clip) are retried until the clip is listed and downloaded.
    [Fact]
    public async Task StopAsync_RetriesTransient503DuringSave()
    {
        var mediaListCalls = 0;
        var downloadCalls = 0;
        var clipBytes = new byte[] { 10, 20, 30, 40 };

        var (gopro, _) = Make(respond: req =>
        {
            var path = Path(req);
            if (path == "/gopro/media/list")
            {
                mediaListCalls++;
                if (mediaListCalls == 1)
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"media":[]}""") };
                if (mediaListCalls <= 3)
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"media":[{"d":"100GOPRO","fs":[{"n":"GX010001.MP4"}]}]}""")
                };
            }

            if (path == "/videos/DCIM/100GOPRO/GX010001.MP4")
            {
                downloadCalls++;
                if (downloadCalls == 1)
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(clipBytes) };
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var store = new InMemoryVideoStore();
        var session = new RecordingSession(gopro, new VideoStorage(System.IO.Path.Combine(_dir, "RetryVideos"), "https://videos.test/"), videoStore: store)
        {
            NewClipPollAttempts = 6,
            NewClipPollInterval = TimeSpan.FromMilliseconds(1),
        };

        await session.StartAsync();
        await session.StopAsync();

        Assert.Equal(RecordingState.Saved, session.State);
        Assert.Null(session.Error);
        Assert.EndsWith("GX010001.MP4", session.SavedFileName);
        Assert.Equal(clipBytes, File.ReadAllBytes(session.SavedFilePath!));
        Assert.Single(store.Saved);
    }

    private sealed class InMemoryVideoStore : IRecordedVideoStore
    {
        public List<RecordedVideoMetadata> Saved { get; } = new();

        public Task SaveVideoAsync(RecordedVideoMetadata video, CancellationToken ct = default)
        {
            Saved.Add(video);
            return Task.CompletedTask;
        }

        public Task<string?> GetLatestVideoFilePathAsync(CancellationToken ct = default)
            => Task.FromResult(Saved.Count > 0 ? Saved[^1].FilePath : null);
    }
}
