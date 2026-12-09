namespace Tests;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OpenGopro;
using SeniorDesign.Components.Pages;
using SeniorDesign.src.VideoCollection;
using SeniorDesign.src.VideoCollection.Livestream;

// TS-11: Verifies the livestream demo: the session starts the server and camera in order, proves the stream
// reached the PC and that the camera recorded to its SD card, retrieves the SD copy after stopping, and
// reports each failure clearly. Also covers the Livestream page and the MediaMTX helpers.
[Trait("Suite", "TS-11")]
public class TS11_LivestreamSessionTests : BunitContext, IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("courtside-ts11-").FullName;
    private readonly string _sampleClip;
    private readonly FakeLivestreamController _camera = new() { StepDelay = TimeSpan.Zero };
    private readonly FakeStreamServer _server;
    private readonly SimulatedSdCard _sdCard;
    private readonly VideoStorage _storage;

    public TS11_LivestreamSessionTests()
    {
        _sampleClip = Path.Combine(_dir, "sample.mp4");
        File.WriteAllBytes(_sampleClip, new byte[2048]);
        _server = new FakeStreamServer(() => _camera.State == LivestreamState.Streaming);
        _sdCard = new SimulatedSdCard(_sampleClip);
        _camera.StreamStopped += _sdCard.AddRecording;
        _storage = new VideoStorage(Path.Combine(_dir, "Videos"), "https://videos.test/");
    }

    void IDisposable.Dispose()
    {
        base.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private LivestreamSession MakeSession(ICameraController? usb = null, bool withUsb = true) =>
        new(_camera, _server, withUsb ? usb ?? _sdCard : null, _storage)
        {
            PollInterval = TimeSpan.FromMilliseconds(10),
            SdConfirmTimeout = TimeSpan.FromMilliseconds(300),
            StreamConfirmTimeout = TimeSpan.FromMilliseconds(300),
            NewClipPollAttempts = 5,
            NewClipPollInterval = TimeSpan.FromMilliseconds(10),
        };

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition not met in time.");
            await Task.Delay(10);
        }
    }

    // TC-11.1 (Integration, simulated camera): Verify that starting goes live with the server's publish URL,
    // and that while live both checks pass: video reaches the server and the camera reports saving to SD.
    [Fact]
    public async Task Start_GoesLive_AndBothLiveChecksPass()
    {
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");

        Assert.Equal(LivestreamPhase.Live, session.Phase);
        Assert.True(_server.IsRunning);
        Assert.Equal(_server.Endpoints.PublishUrl, _camera.LastOptions!.RtmpUrl);
        Assert.True(_camera.LastOptions.SaveToSdCard);

        await WaitUntil(() => session.StreamCheck.Result == CheckResult.Passed && session.SdSavingCheck.Result == CheckResult.Passed);
        Assert.Contains("receiving video", session.StreamCheck.Detail);
        Assert.True(session.ServerStats!.BytesReceived > 0);
        await session.StopAsync();
    }

    // TC-11.2 (Integration, simulated camera): Verify that stopping finds the new clip on the SD card,
    // downloads it, and makes it available to play.
    [Fact]
    public async Task Stop_FindsAndDownloadsSdCopy()
    {
        _sdCard.AddRecording(); // a clip that was already on the card must not count
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");
        await session.StopAsync();

        Assert.Equal(LivestreamPhase.Finished, session.Phase);
        Assert.Equal(CheckResult.Passed, session.SdClipCheck.Result);
        Assert.Contains("GX010002.MP4", session.SdClipCheck.Detail);
        Assert.True(File.Exists(session.SavedFilePath));
        Assert.StartsWith("https://videos.test/", session.SavedFileUrl);
        Assert.Equal(LivestreamState.WifiReady, _camera.State);
    }

    // TC-11.3 (Unit): Verify that if the camera says it is streaming but no video reaches the server, the
    // stream check fails with a hint about the address and firewall.
    [Fact]
    public async Task NoVideoAtServer_StreamCheckFails()
    {
        _server.DropIncomingStream = true;
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");

        await WaitUntil(() => session.StreamCheck.Result == CheckResult.Failed);
        Assert.Contains("firewall", session.StreamCheck.Detail);
        await session.StopAsync();
    }

    // TC-11.4 (Unit): Verify that if the camera never reports saving to SD, the SD saving check fails.
    [Fact]
    public async Task CameraNotSavingToSd_SdSavingCheckFails()
    {
        _camera.ReportsSavingToSd = false;
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");

        await WaitUntil(() => session.SdSavingCheck.Result == CheckResult.Failed);
        await session.StopAsync();
    }

    // TC-11.5 (Unit): Verify that without a USB connection the SD clip check is skipped with an explanation,
    // and streaming still works.
    [Fact]
    public async Task NoUsb_SdClipCheckSkipped()
    {
        var session = MakeSession(withUsb: false);
        await session.StartAsync("CourtWifi", "secret");
        await session.StopAsync();

        Assert.Equal(CheckResult.Skipped, session.SdClipCheck.Result);
        Assert.Contains("COURTSIDE_GOPRO_SERIAL", session.SdClipCheck.Detail);
        Assert.Equal(LivestreamPhase.Finished, session.Phase);
    }

    // TC-11.6 (Unit): Verify that if no new clip appears on the SD card after stopping, the clip check fails.
    [Fact]
    public async Task NoNewClip_SdClipCheckFails()
    {
        _camera.StreamStopped -= _sdCard.AddRecording;
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");
        await session.StopAsync();

        Assert.Equal(CheckResult.Failed, session.SdClipCheck.Result);
        Assert.Null(session.SavedFileName);
    }

    // TC-11.7 (Unit): Verify that a failure while joining Wi-Fi is reported and the session can be started again.
    [Fact]
    public async Task JoinWifiFails_ReportsErrorAndCanRetry()
    {
        var session = MakeSession();
        var failOnJoin = new FailingStep(_camera, LivestreamState.JoiningWifi, "The camera could not join \"CourtWifi\".");

        await session.StartAsync("CourtWifi", "wrong");

        Assert.Equal(LivestreamPhase.Idle, session.Phase);
        Assert.Contains("could not join", session.Error);
        Assert.True(session.CanStart);
        failOnJoin.Dispose();
    }

    // TC-11.8 (Unit): Verify that if the camera drops the stream while live, the session ends and shows the error.
    [Fact]
    public async Task CameraDropsStream_SessionEndsWithError()
    {
        var session = MakeSession();
        await session.StartAsync("CourtWifi", "secret");

        _camera.SimulateStreamFailure();

        Assert.Equal(LivestreamPhase.Finished, session.Phase);
        Assert.Contains("LiveStreamErrorNetwork", session.Error);
        Assert.True(session.CanStart);
    }

    // TC-11.9 (Unit): Verify that the Livestream page starts the stream, shows LIVE and "Saving to SD: Yes",
    // and after Stop shows all three checks passing and plays the SD copy.
    [Fact]
    public void Page_StartAndStop_ShowsLiveThenChecksAndSdCopy()
    {
        var session = MakeSession();
        Services.AddSingleton(session);
        var cut = Render<Livestream>();

        Assert.True(cut.Find(".start-stream-btn").HasAttribute("disabled")); // no Wi-Fi network entered yet
        cut.Find(".ssid-input").Change("CourtWifi");
        cut.Find(".password-input").Change("secret");
        cut.Find(".start-stream-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("LIVE", cut.Find(".start-row .live-badge").TextContent);
            Assert.Equal("Yes", cut.Find(".sd-badge").TextContent.Trim());
            Assert.Equal("Passed", cut.Find(".check-stream").GetAttribute("data-result"));
            Assert.False(cut.Find(".stop-stream-btn").HasAttribute("disabled"));
        }, TimeSpan.FromSeconds(3));

        cut.Find(".stop-stream-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("Passed", cut.Find(".check-sd-saving").GetAttribute("data-result"));
            Assert.Equal("Passed", cut.Find(".check-sd-clip").GetAttribute("data-result"));
            Assert.StartsWith("https://videos.test/", cut.Find(".stream-clip video").GetAttribute("src"));
        }, TimeSpan.FromSeconds(3));
    }

    // TC-11.10 (Unit): Verify that the page labels a simulated session so a demo can't be mistaken for the real camera.
    [Fact]
    public void Page_Simulated_ShowsBadge()
    {
        Services.AddSingleton(new LivestreamSession(_camera, _server, null, _storage) { IsSimulated = true });
        Assert.Contains("Simulated camera", Render<Livestream>().Find(".simulated-badge").TextContent);
    }

    // TC-11.11 (Unit): Verify that MediaMTX path stats are read from its API response, in both the v1.22 field
    // names (online, inboundBytes, readerCount) and the older ones (ready, bytesReceived, readers).
    [Fact]
    public void MediaMtx_ParsesPathStats()
    {
        Assert.Equal(new StreamServerStats(true, 2097152, 2), MediaMtxServer.ParsePathStats("""
            {"name":"gopro","online":true,"inboundBytes":2097152,"readerCount":2,"ready":true,"bytesReceived":1}
            """));
        Assert.Equal(new StreamServerStats(true, 1048576, 1), MediaMtxServer.ParsePathStats("""
            {"name":"gopro","ready":true,"bytesReceived":1048576,"readers":[{"type":"rtspSession","id":"1"}]}
            """));
        Assert.Equal(new StreamServerStats(false, 0, 0), MediaMtxServer.ParsePathStats("""{"name":"gopro","online":false}"""));
    }

    // TC-11.12 (Unit): Verify that the generated MediaMTX config turns on the API, RTMP, RTSP and WebRTC and
    // declares the stream path.
    [Fact]
    public void MediaMtx_ConfigEnablesWhatTheAppUses()
    {
        var config = new MediaMtxServer("mediamtx").BuildConfig();
        Assert.Contains("api: true", config);
        Assert.Contains("rtmpAddress: :1935", config);
        Assert.Contains("rtspAddress: :8554", config);
        Assert.Contains("webrtcAddress: :8889", config);
        Assert.Contains("  gopro:", config);
    }

    /// <summary>Makes the fake camera fail when it enters a given state.</summary>
    private sealed class FailingStep : IDisposable
    {
        private readonly FakeLivestreamController _camera;
        private readonly LivestreamState _state;
        private readonly string _message;

        public FailingStep(FakeLivestreamController camera, LivestreamState state, string message)
        {
            (_camera, _state, _message) = (camera, state, message);
            _camera.Changed += OnChanged;
        }

        private void OnChanged()
        {
            if (_camera.State == _state) _camera.FailNextStepWith = _message;
        }

        public void Dispose() => _camera.Changed -= OnChanged;
    }
}
