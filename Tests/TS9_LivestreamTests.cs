namespace Tests;
using Google.Protobuf;
using OpenGopro;
using SeniorDesign.src.VideoCollection.Livestream;
using SeniorDesign.src.VideoCollection.Livestream.Ble;
using static SeniorDesign.src.VideoCollection.Livestream.Ble.GoProBleIds;

// TS-9: Verifies the GoPro RTMP livestream control over BLE: packet framing, request/response matching,
// and the connect -> join Wi-Fi -> start -> stop sequence against a simulated camera.
[Trait("Suite", "TS-9")]
public class TS9_LivestreamTests
{
    private const string Ssid = "CourtWifi";
    private const string RtmpUrl = "rtmp://192.168.137.1:1935/gopro";

    // TC-9.1 (Unit): Verify that a short message is sent as one packet with a general (5-bit length) header.
    [Fact]
    public void Fragment_ShortMessage_UsesGeneralHeader()
    {
        var packets = BlePacketFramer.Fragment([0x01, 0x01, 0x01]);
        Assert.Equal(new byte[] { 0x03, 0x01, 0x01, 0x01 }, Assert.Single(packets));
    }

    // TC-9.2 (Unit): Verify that a 50-byte message uses an extended 13-bit header, continuation packets, and
    // no packet longer than 20 bytes, and that reassembling the packets gives back the original message.
    [Fact]
    public void Fragment_LongMessage_SplitsAndReassembles()
    {
        var message = Enumerable.Range(0, 50).Select(i => (byte)i).ToArray();
        var packets = BlePacketFramer.Fragment(message);

        Assert.Equal(new byte[] { 0x20, 50 }, packets[0][..2]);
        Assert.All(packets.Skip(1), p => Assert.Equal(0x80, p[0]));
        Assert.All(packets, p => Assert.True(p.Length <= BlePacketFramer.MaxPacketLength));

        var accumulator = new BlePacketAccumulator();
        var results = packets.Select(p => accumulator.Add(p)).ToList();
        Assert.All(results.SkipLast(1), Assert.Null);
        Assert.Equal(message, results.Last());
    }

    // TC-9.3 (Unit): Verify that the accumulator reads an extended 16-bit header and drops a continuation
    // packet that arrives without a start packet.
    [Fact]
    public void Accumulator_Handles16BitHeader_AndIgnoresStrayContinuation()
    {
        var accumulator = new BlePacketAccumulator();
        Assert.Null(accumulator.Add([0x80, 0xAA]));
        Assert.Equal(new byte[] { 0xAA, 0xBB }, accumulator.Add([0x40, 0x00, 0x02, 0xAA, 0xBB]));
    }

    // TC-9.4 (Unit): Verify that a shutter command is written as [0x03, 0x01, 0x01, 0x01] and that a non-zero
    // status from the camera is reported as an error.
    [Fact]
    public async Task SendCommand_WritesTlv_AndThrowsOnErrorStatus()
    {
        var camera = new SimulatedGoPro();
        var client = new GoProBleClient(camera);

        await client.SendCommandAsync(CommandIds.SetShutter, [1]);
        Assert.Equal(new byte[] { 0x03, 0x01, 0x01, 0x01 }, camera.Packets.Single().Packet);

        camera.ShutterStatus = 1;
        await Assert.ThrowsAsync<GoProBleException>(() => client.SendCommandAsync(CommandIds.SetShutter, [0]));
    }

    // TC-9.5 (Unit): Verify that a request the camera never answers fails with a timeout.
    [Fact]
    public async Task Request_NoAnswer_TimesOut()
    {
        var camera = new SimulatedGoPro { Silent = true };
        var client = new GoProBleClient(camera) { ResponseTimeout = TimeSpan.FromMilliseconds(50) };

        await Assert.ThrowsAsync<TimeoutException>(() => client.SendCommandAsync(CommandIds.SetShutter, [1]));
    }

    // TC-9.6 (Integration, simulated camera): Verify the full livestream sequence: connect, join a new Wi-Fi
    // network, start streaming with the requested settings, and stop.
    [Fact]
    public async Task FullSequence_ConnectJoinStartStop()
    {
        var camera = new SimulatedGoPro();
        var controller = MakeController(camera);

        await controller.ConnectAsync();
        Assert.Equal(LivestreamState.Connected, controller.State);

        await controller.JoinWifiAsync(Ssid, "secret");
        Assert.Equal(LivestreamState.WifiReady, controller.State);
        var connect = RequestConnectNew.Parser.ParseFrom(camera.Body(FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectNew));
        Assert.Equal((Ssid, "secret", true), (connect.Ssid, connect.Password, connect.BypassEulaCheck));

        await controller.StartAsync(new LivestreamOptions(RtmpUrl));
        Assert.Equal(LivestreamState.Streaming, controller.State);
        Assert.Equal(EnumLiveStreamStatus.LiveStreamStateStreaming, controller.CameraStatus!.State);

        var mode = RequestSetLiveStreamMode.Parser.ParseFrom(camera.Body(FeatureIds.Command, ActionIds.SetLivestreamMode));
        Assert.Equal(RtmpUrl, mode.Url);
        Assert.True(mode.Encode);
        Assert.Equal(EnumWindowSize.WindowSize1080, mode.WindowSize);
        Assert.Equal(EnumLens.LensLinear, mode.Lens);

        await controller.StopAsync();
        Assert.Equal(LivestreamState.WifiReady, controller.State);

        // Shutter off before configuring, on once READY, off again to stop.
        Assert.Equal(
            new[] { "shutter 0", "livestream mode", "shutter 1", "shutter 0" },
            camera.Messages.Where(m => m.Channel == GoProChannel.Command).Select(m => Describe(m.Message)));
    }

    // TC-9.7 (Unit): Verify that joining a network the camera already knows uses RequestConnect, not RequestConnectNew.
    [Fact]
    public async Task JoinWifi_KnownNetwork_UsesRequestConnect()
    {
        var camera = new SimulatedGoPro { NetworkAlreadyConfigured = true };
        var controller = MakeController(camera);
        await controller.ConnectAsync();

        await controller.JoinWifiAsync(Ssid, "secret");

        Assert.Equal(LivestreamState.WifiReady, controller.State);
        Assert.Equal(Ssid, RequestConnect.Parser.ParseFrom(camera.Body(FeatureIds.NetworkManagement, ActionIds.RequestWifiConnect)).Ssid);
        Assert.DoesNotContain(camera.Messages, m => GoProBleClient.IsProtobuf(m.Message, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectNew));
    }

    // TC-9.8 (Unit): Verify that joining a network the camera can't see fails with a clear error and
    // leaves the controller connected.
    [Fact]
    public async Task JoinWifi_NetworkNotFound_FailsAndStaysConnected()
    {
        var camera = new SimulatedGoPro();
        var controller = MakeController(camera);
        await controller.ConnectAsync();

        var e = await Assert.ThrowsAsync<GoProBleException>(() => controller.JoinWifiAsync("OtherNetwork", "x"));

        Assert.Contains("OtherNetwork", e.Message);
        Assert.Equal(LivestreamState.Connected, controller.State);
        Assert.Equal(e.Message, controller.Error);
    }

    // TC-9.9 (Unit): Verify that when the camera reports a failed livestream during setup, starting fails and
    // the shutter is never pressed.
    [Fact]
    public async Task Start_CameraReportsFailure_FailsWithoutPressingShutter()
    {
        var camera = new SimulatedGoPro { FailConfiguration = true };
        var controller = MakeController(camera);
        await controller.ConnectAsync();
        await controller.JoinWifiAsync(Ssid, "secret");

        await Assert.ThrowsAsync<GoProBleException>(() => controller.StartAsync(new LivestreamOptions(RtmpUrl)));

        Assert.Equal(LivestreamState.WifiReady, controller.State);
        Assert.DoesNotContain(camera.Messages, m => m.Channel == GoProChannel.Command && Describe(m.Message) == "shutter 1");
    }

    // TC-9.10 (Unit): Verify that a failure notification while streaming moves the controller out of Streaming
    // and records the error.
    [Fact]
    public async Task Streaming_FailureNotification_StopsAndSetsError()
    {
        var camera = new SimulatedGoPro();
        var controller = MakeController(camera);
        await controller.ConnectAsync();
        await controller.JoinWifiAsync(Ssid, "secret");
        await controller.StartAsync(new LivestreamOptions(RtmpUrl));

        camera.NotifyStatus(EnumLiveStreamStatus.LiveStreamStateFailedStayOn, EnumLiveStreamError.LiveStreamErrorNetwork);

        Assert.Equal(LivestreamState.WifiReady, controller.State);
        Assert.Contains("LiveStreamErrorNetwork", controller.Error);
    }

    // TC-9.11 (Unit): Verify that starting before the camera is on Wi-Fi is refused.
    [Fact]
    public async Task Start_BeforeJoiningWifi_Throws()
    {
        var controller = MakeController(new SimulatedGoPro());
        await controller.ConnectAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.StartAsync(new LivestreamOptions(RtmpUrl)));
    }

    // TC-9.12 (Unit): Verify that livestream options reject non-RTMP URLs and bitrates outside 800-8000 Kbps.
    [Theory]
    [InlineData("http://example.com/live", 4000, 6000, 8000)]
    [InlineData(RtmpUrl, 500, 6000, 8000)]
    [InlineData(RtmpUrl, 4000, 6000, 9000)]
    [InlineData(RtmpUrl, 4000, 3000, 8000)]
    public void Options_Invalid_Throw(string url, int min, int start, int max)
    {
        var options = new LivestreamOptions(url) { MinBitrateKbps = min, StartingBitrateKbps = start, MaxBitrateKbps = max };
        Assert.ThrowsAny<ArgumentException>(options.Validate);
    }

    // TC-9.13 (Unit): Verify that the MediaMTX endpoints publish over RTMP to this PC and read back over local RTSP.
    [Fact]
    public void Endpoints_ForMediaMtx()
    {
        var e = LivestreamEndpoints.ForMediaMtx("192.168.137.1");
        Assert.Equal("rtmp://192.168.137.1:1935/gopro", e.PublishUrl);
        Assert.Equal("rtsp://127.0.0.1:8554/gopro", e.ReadUrl);
    }

    // TC-9.14 (Unit): Verify that losing the BLE link moves the controller to Disconnected with an error.
    [Fact]
    public async Task BleDisconnect_MovesToDisconnected()
    {
        var camera = new SimulatedGoPro();
        var controller = MakeController(camera);
        await controller.ConnectAsync();

        camera.DropConnection();

        Assert.Equal(LivestreamState.Disconnected, controller.State);
        Assert.NotNull(controller.Error);
    }

    // TC-9.15 (Unit): Verify that when the camera reports it can't save to SD while streaming, starting with
    // SaveToSdCard fails before anything is sent, and starting without it works.
    [Fact]
    public async Task Start_CameraCantSaveToSd_RefusesSaveToSdCard()
    {
        var camera = new SimulatedGoPro { CanSaveToSd = false };
        var controller = MakeController(camera);
        await controller.ConnectAsync();
        await controller.JoinWifiAsync(Ssid, "secret");
        Assert.False(controller.CameraStatus!.CanSaveToSd);

        var e = await Assert.ThrowsAsync<GoProBleException>(() => controller.StartAsync(new LivestreamOptions(RtmpUrl)));
        Assert.Contains("SD card", e.Message);
        Assert.DoesNotContain(camera.Messages, m => m.Channel == GoProChannel.Command);

        await controller.StartAsync(new LivestreamOptions(RtmpUrl) { SaveToSdCard = false });
        Assert.Equal(LivestreamState.Streaming, controller.State);
    }

    private static GoProLivestreamController MakeController(SimulatedGoPro camera) =>
        new(new GoProBleClient(camera) { ResponseTimeout = TimeSpan.FromSeconds(2) })
        {
            KeepAliveInterval = TimeSpan.Zero,
            ReadyToShutterDelay = TimeSpan.Zero,
            WifiScanTimeout = TimeSpan.FromSeconds(2),
            WifiConnectTimeout = TimeSpan.FromSeconds(2),
            ConfigureTimeout = TimeSpan.FromSeconds(2),
            StreamStartTimeout = TimeSpan.FromSeconds(2),
        };

    private static string Describe(byte[] m) =>
        m[0] == CommandIds.SetShutter ? $"shutter {m[2]}"
        : GoProBleClient.IsProtobuf(m, FeatureIds.Command, ActionIds.SetLivestreamMode) ? "livestream mode"
        : BitConverter.ToString(m);
}

/// <summary>
/// A GoPro that answers over the real packet framing, following the message flow of a HERO10 in the Open GoPro spec.
/// Responses are sent from inside WriteAsync, which also checks the client registers waiters before writing.
/// </summary>
internal sealed class SimulatedGoPro : IGoProBleTransport
{
    private readonly Dictionary<GoProChannel, BlePacketAccumulator> _incoming =
        Enum.GetValues<GoProChannel>().ToDictionary(c => c, _ => new BlePacketAccumulator());

    public bool Silent { get; init; }
    public bool NetworkAlreadyConfigured { get; init; }
    public bool FailConfiguration { get; init; }
    public byte ShutterStatus { get; set; }
    public bool? CanSaveToSd { get; init; }

    public List<(GoProChannel Channel, byte[] Packet)> Packets { get; } = new();
    public List<(GoProChannel Channel, byte[] Message)> Messages { get; } = new();

    public bool IsConnected { get; private set; }
    public event Action<GoProChannel, byte[]>? PacketReceived;
    public event Action? Disconnected;

    public Task ConnectAsync(CancellationToken ct = default)
    {
        IsConnected = true;
        return Task.CompletedTask;
    }

    /// <summary>The protobuf body of the last message sent with this feature and action.</summary>
    public byte[] Body(byte feature, byte action) =>
        Messages.Last(m => GoProBleClient.IsProtobuf(m.Message, feature, action)).Message[2..];

    public void DropConnection()
    {
        IsConnected = false;
        Disconnected?.Invoke();
    }

    public void NotifyStatus(EnumLiveStreamStatus status, EnumLiveStreamError error = EnumLiveStreamError.LiveStreamErrorNone) =>
        Send(GoProChannel.Query, FeatureIds.Query, ActionIds.LivestreamStatusNotification,
            new NotifyLiveStreamStatus { LiveStreamStatus = status, LiveStreamError = error });

    public Task WriteAsync(GoProChannel channel, byte[] packet, CancellationToken ct = default)
    {
        Assert.True(packet.Length <= BlePacketFramer.MaxPacketLength);
        Packets.Add((channel, packet));
        var message = _incoming[channel].Add(packet);
        if (message is not null)
        {
            Messages.Add((channel, message));
            if (!Silent) Respond(channel, message);
        }
        return Task.CompletedTask;
    }

    private void Respond(GoProChannel channel, byte[] m)
    {
        switch (channel)
        {
            case GoProChannel.Command when m[0] == CommandIds.SetShutter:
                SendRaw(GoProChannel.Command, [CommandIds.SetShutter, ShutterStatus]);
                if (ShutterStatus == 0 && m[2] == 1) NotifyStatus(EnumLiveStreamStatus.LiveStreamStateStreaming);
                break;

            case GoProChannel.Settings:
                SendRaw(GoProChannel.Settings, [m[0], 0]);
                break;

            case GoProChannel.Query when Is(m, FeatureIds.Query, ActionIds.GetLivestreamStatus):
                var status = new NotifyLiveStreamStatus { LiveStreamStatus = EnumLiveStreamStatus.LiveStreamStateIdle };
                if (CanSaveToSd is { } canSave) status.LiveStreamEncodeSupported = canSave;
                Send(GoProChannel.Query, FeatureIds.Query, ActionIds.GetLivestreamStatusResponse, status);
                break;

            case GoProChannel.Command when Is(m, FeatureIds.Command, ActionIds.SetLivestreamMode):
                Send(GoProChannel.Command, FeatureIds.Command, ActionIds.SetLivestreamModeResponse,
                    new ResponseGeneric { Result = EnumResultGeneric.ResultSuccess });
                NotifyStatus(EnumLiveStreamStatus.LiveStreamStateConfig);
                if (FailConfiguration)
                    NotifyStatus(EnumLiveStreamStatus.LiveStreamStateFailedStayOn, EnumLiveStreamError.LiveStreamErrorCreatestream);
                else
                    NotifyStatus(EnumLiveStreamStatus.LiveStreamStateReady);
                break;

            case GoProChannel.NetworkManagement when Is(m, FeatureIds.NetworkManagement, ActionIds.ScanWifiNetworks):
                Send(channel, FeatureIds.NetworkManagement, ActionIds.ScanWifiNetworksResponse,
                    new ResponseStartScanning { Result = EnumResultGeneric.ResultSuccess, ScanningState = EnumScanning.ScanningStarted });
                Send(channel, FeatureIds.NetworkManagement, ActionIds.NotifStartScan,
                    new NotifStartScanning { ScanningState = EnumScanning.ScanningSuccess, ScanId = 7, TotalEntries = 2, TotalConfiguredSsid = 0 });
                break;

            case GoProChannel.NetworkManagement when Is(m, FeatureIds.NetworkManagement, ActionIds.GetApEntries):
                var entries = new ResponseGetApEntries { Result = EnumResultGeneric.ResultSuccess, ScanId = 7 };
                entries.Entries.Add(Entry("Neighbours", (int)EnumScanEntryFlags.ScanFlagAuthenticated));
                entries.Entries.Add(Entry("CourtWifi", (int)EnumScanEntryFlags.ScanFlagAuthenticated
                    | (NetworkAlreadyConfigured ? (int)EnumScanEntryFlags.ScanFlagConfigured : 0)));
                Send(channel, FeatureIds.NetworkManagement, ActionIds.GetApEntriesResponse, entries);
                break;

            case GoProChannel.NetworkManagement when Is(m, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectNew):
                Send(channel, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectNewResponse,
                    new ResponseConnectNew { Result = EnumResultGeneric.ResultSuccess, ProvisioningState = EnumProvisioning.ProvisioningStarted, TimeoutSeconds = 30 });
                Send(channel, FeatureIds.NetworkManagement, ActionIds.NotifProvisioningState,
                    new NotifProvisioningState { ProvisioningState = EnumProvisioning.ProvisioningSuccessNewAp });
                break;

            case GoProChannel.NetworkManagement when Is(m, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnect):
                // A known network can connect straight away, with no provisioning notification.
                Send(channel, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectResponse,
                    new ResponseConnect { Result = EnumResultGeneric.ResultSuccess, ProvisioningState = EnumProvisioning.ProvisioningSuccessOldAp, TimeoutSeconds = 30 });
                break;
        }
    }

    private static ResponseGetApEntries.Types.ScanEntry Entry(string ssid, int flags) =>
        new() { Ssid = ssid, SignalStrengthBars = 3, SignalFrequencyMhz = 2437, ScanEntryFlags = flags };

    private static bool Is(byte[] m, byte feature, byte action) => GoProBleClient.IsProtobuf(m, feature, action);

    private void Send(GoProChannel channel, byte feature, byte action, IMessage body) =>
        SendRaw(channel, [feature, action, .. body.ToByteArray()]);

    private void SendRaw(GoProChannel channel, byte[] message)
    {
        foreach (var packet in BlePacketFramer.Fragment(message))
            PacketReceived?.Invoke(channel, packet);
    }

    public ValueTask DisposeAsync()
    {
        IsConnected = false;
        Disconnected?.Invoke();
        return ValueTask.CompletedTask;
    }
}
