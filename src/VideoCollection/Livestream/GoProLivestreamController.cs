using Google.Protobuf;
using OpenGopro;
using SeniorDesign.src.VideoCollection.Livestream.Ble;
using static SeniorDesign.src.VideoCollection.Livestream.Ble.GoProBleIds;

namespace SeniorDesign.src.VideoCollection.Livestream;

/// <summary>
/// RTMP livestream over the Open GoPro BLE API. Follows the same sequence as the official Python SDK
/// (open_gopro/features/streaming/livestream.py):
///   1. connect over BLE, register for livestream status updates, start the keep-alive
///   2. scan for the Wi-Fi network and join it (RequestConnect if the camera knows it, else RequestConnectNew)
///   3. shutter off, SetLivestreamMode, wait for READY, wait briefly, shutter on, wait for STREAMING
///   4. to stop: shutter off
/// </summary>
public sealed class GoProLivestreamController : ILivestreamController
{
    private readonly GoProBleClient _client;
    private CancellationTokenSource? _keepAliveCts;
    private Task? _keepAliveLoop;

    public GoProLivestreamController(GoProBleClient client)
    {
        _client = client;
        _client.MessageReceived += OnMessageReceived;
        _client.Disconnected += OnDisconnected;
    }

    /// <summary>How often to send the keep-alive. The camera sleeps without one. Zero disables it (tests).</summary>
    public TimeSpan KeepAliveInterval { get; init; } = TimeSpan.FromSeconds(3);
    public TimeSpan WifiScanTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan WifiConnectTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan ConfigureTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan StreamStartTimeout { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>Pause between READY and pressing the shutter. The Python SDK waits 2 s here.</summary>
    public TimeSpan ReadyToShutterDelay { get; init; } = TimeSpan.FromSeconds(2);

    public LivestreamState State { get; private set; } = LivestreamState.Disconnected;
    public LivestreamStatus? CameraStatus { get; private set; }
    public string? Error { get; private set; }

    public event Action? Changed;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (State != LivestreamState.Disconnected) return;

        await RunStepAsync(LivestreamState.Connecting, LivestreamState.Disconnected, ct, async stepCt =>
        {
            await _client.ConnectAsync(stepCt);

            var request = new RequestGetLiveStreamStatus();
            request.RegisterLiveStreamStatus.Add([
                EnumRegisterLiveStreamStatus.RegisterLiveStreamStatusStatus,
                EnumRegisterLiveStreamStatus.RegisterLiveStreamStatusError,
                EnumRegisterLiveStreamStatus.RegisterLiveStreamStatusMode,
                EnumRegisterLiveStreamStatus.RegisterLiveStreamStatusBitrate,
            ]);
            var status = await _client.RequestProtobufAsync(
                GoProChannel.Query, FeatureIds.Query, ActionIds.GetLivestreamStatus, request,
                ActionIds.GetLivestreamStatusResponse, NotifyLiveStreamStatus.Parser, stepCt);
            ApplyStatus(status);

            StartKeepAlive();
            return LivestreamState.Connected;
        });
    }

    public async Task JoinWifiAsync(string ssid, string password, CancellationToken ct = default)
    {
        RequireState(nameof(JoinWifiAsync), LivestreamState.Connected, LivestreamState.WifiReady);

        await RunStepAsync(LivestreamState.JoiningWifi, LivestreamState.Connected, ct, async stepCt =>
        {
            var entry = await FindNetworkAsync(ssid, stepCt);

            var provisioned = _client.WaitForProtobufAsync(
                GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.NotifProvisioningState,
                NotifProvisioningState.Parser, n => IsProvisioningFinished(n.ProvisioningState), WifiConnectTimeout, stepCt);

            EnumResultGeneric result;
            EnumProvisioning state;
            if ((entry.ScanEntryFlags & (int)EnumScanEntryFlags.ScanFlagConfigured) != 0)
            {
                var response = await _client.RequestProtobufAsync(
                    GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnect,
                    new RequestConnect { Ssid = ssid }, ActionIds.RequestWifiConnectResponse, ResponseConnect.Parser, stepCt);
                (result, state) = (response.Result, response.ProvisioningState);
            }
            else
            {
                // bypass_eula_check lets the camera join a network with no internet, such as a laptop hotspot.
                var response = await _client.RequestProtobufAsync(
                    GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.RequestWifiConnectNew,
                    new RequestConnectNew { Ssid = ssid, Password = password, BypassEulaCheck = true },
                    ActionIds.RequestWifiConnectNewResponse, ResponseConnectNew.Parser, stepCt);
                (result, state) = (response.Result, response.ProvisioningState);
            }
            EnsureSuccess(result, $"joining \"{ssid}\"");

            // The response can already say the camera is connected (for example to a network it knew).
            if (!IsProvisioningFinished(state))
                state = (await provisioned).ProvisioningState;

            if (state is not (EnumProvisioning.ProvisioningSuccessNewAp or EnumProvisioning.ProvisioningSuccessOldAp))
                throw new GoProBleException($"The camera could not join \"{ssid}\" ({state}).");

            return LivestreamState.WifiReady;
        });
    }

    public async Task StartAsync(LivestreamOptions options, CancellationToken ct = default)
    {
        RequireState(nameof(StartAsync), LivestreamState.WifiReady);
        options.Validate();
        if (options.SaveToSdCard && CameraStatus?.CanSaveToSd == false)
            throw new GoProBleException(
                "This camera reports it can't save to the SD card while livestreaming. Check the SD card is in and has space.");

        await RunStepAsync(LivestreamState.Configuring, LivestreamState.WifiReady, ct, async stepCt =>
        {
            await _client.SendCommandAsync(CommandIds.SetShutter, [0], stepCt);

            var ready = WaitForStatusAsync(
                s => s is EnumLiveStreamStatus.LiveStreamStateReady || IsStreamFailure(s), ConfigureTimeout, stepCt);
            var response = await _client.RequestProtobufAsync(
                GoProChannel.Command, FeatureIds.Command, ActionIds.SetLivestreamMode, options.ToRequest(),
                ActionIds.SetLivestreamModeResponse, ResponseGeneric.Parser, stepCt);
            EnsureSuccess(response.Result, "the livestream settings");
            EnsureStatus(await ready, EnumLiveStreamStatus.LiveStreamStateReady);

            if (ReadyToShutterDelay > TimeSpan.Zero)
                await Task.Delay(ReadyToShutterDelay, stepCt);

            SetState(LivestreamState.Starting);
            var streaming = WaitForStatusAsync(
                s => s is EnumLiveStreamStatus.LiveStreamStateStreaming || IsStreamFailure(s), StreamStartTimeout, stepCt);
            await _client.SendCommandAsync(CommandIds.SetShutter, [1], stepCt);
            EnsureStatus(await streaming, EnumLiveStreamStatus.LiveStreamStateStreaming);

            return LivestreamState.Streaming;
        });
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        RequireState(nameof(StopAsync), LivestreamState.Starting, LivestreamState.Streaming);

        await RunStepAsync(LivestreamState.Stopping, LivestreamState.Streaming, ct, async stepCt =>
        {
            await _client.SendCommandAsync(CommandIds.SetShutter, [0], stepCt);
            return LivestreamState.WifiReady;
        });
    }

    private async Task<ResponseGetApEntries.Types.ScanEntry> FindNetworkAsync(string ssid, CancellationToken ct)
    {
        var scanned = _client.WaitForProtobufAsync(
            GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.NotifStartScan,
            NotifStartScanning.Parser, n => n.ScanningState != EnumScanning.ScanningStarted, WifiScanTimeout, ct);

        var started = await _client.RequestProtobufAsync(
            GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.ScanWifiNetworks,
            new RequestStartScan(), ActionIds.ScanWifiNetworksResponse, ResponseStartScanning.Parser, ct);
        EnsureSuccess(started.Result, "the Wi-Fi scan");

        var scan = await scanned;
        if (scan.ScanningState != EnumScanning.ScanningSuccess)
            throw new GoProBleException($"The camera's Wi-Fi scan failed ({scan.ScanningState}).");

        var entries = await _client.RequestProtobufAsync(
            GoProChannel.NetworkManagement, FeatureIds.NetworkManagement, ActionIds.GetApEntries,
            new RequestGetApEntries { StartIndex = 0, MaxEntries = Math.Max(scan.TotalEntries, 1), ScanId = scan.ScanId },
            ActionIds.GetApEntriesResponse, ResponseGetApEntries.Parser, ct);
        EnsureSuccess(entries.Result, "the Wi-Fi scan results");

        return entries.Entries.FirstOrDefault(e => e.Ssid == ssid)
            ?? throw new GoProBleException(
                $"The camera can't see the Wi-Fi network \"{ssid}\". Check it is in range and on a band the camera supports. " +
                $"Networks it found: {string.Join(", ", entries.Entries.Select(e => e.Ssid))}.");
    }

    private Task<NotifyLiveStreamStatus> WaitForStatusAsync(Func<EnumLiveStreamStatus, bool> until, TimeSpan timeout, CancellationToken ct) =>
        _client.WaitForProtobufAsync(
            GoProChannel.Query, FeatureIds.Query, ActionIds.LivestreamStatusNotification,
            NotifyLiveStreamStatus.Parser, n => n.HasLiveStreamStatus && until(n.LiveStreamStatus), timeout, ct);

    private void OnMessageReceived(GoProChannel channel, byte[] message)
    {
        if (channel != GoProChannel.Query || !GoProBleClient.IsProtobuf(message, FeatureIds.Query, ActionIds.LivestreamStatusNotification))
            return;

        try
        {
            ApplyStatus(NotifyLiveStreamStatus.Parser.ParseFrom(message, 2, message.Length - 2));
        }
        catch (InvalidProtocolBufferException e)
        {
            CrashLog.Write("GoProLivestream", $"Bad livestream status notification: {e.Message}");
        }
    }

    private void OnDisconnected()
    {
        if (State == LivestreamState.Disconnected) return;
        // The camera may keep streaming on its own, but it can't be controlled until BLE reconnects.
        Error = "Lost the Bluetooth connection to the camera.";
        SetState(LivestreamState.Disconnected);
    }

    private void ApplyStatus(NotifyLiveStreamStatus n)
    {
        // Notifications can carry only the fields that changed, so merge them into what we already know.
        var previous = CameraStatus ?? LivestreamStatus.Idle;
        CameraStatus = new LivestreamStatus(
            n.HasLiveStreamStatus ? n.LiveStreamStatus : previous.State,
            n.HasLiveStreamError ? n.LiveStreamError : previous.Error,
            n.HasLiveStreamEncode ? n.LiveStreamEncode : previous.IsSavingToSd,
            n.HasLiveStreamBitrate ? n.LiveStreamBitrate : previous.BitrateKbps,
            n.HasLiveStreamEncodeSupported ? n.LiveStreamEncodeSupported : previous.CanSaveToSd,
            n.HasLiveStreamMinimumStreamBitrate ? n.LiveStreamMinimumStreamBitrate : previous.CameraMinBitrateKbps,
            n.HasLiveStreamMaximumStreamBitrate ? n.LiveStreamMaximumStreamBitrate : previous.CameraMaxBitrateKbps);

        if (State == LivestreamState.Streaming && IsStreamFailure(CameraStatus.State))
        {
            Error = $"The livestream stopped: {CameraStatus.Error}.";
            State = LivestreamState.WifiReady;
        }
        Changed?.Invoke();
    }

    private void StartKeepAlive()
    {
        if (KeepAliveInterval <= TimeSpan.Zero || _keepAliveLoop is not null) return;

        _keepAliveCts = new CancellationTokenSource();
        var ct = _keepAliveCts.Token;
        _keepAliveLoop = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(KeepAliveInterval);
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    await _client.SetSettingAsync(SettingIds.Led, SettingIds.KeepAliveValue, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CrashLog.Write("GoProLivestream", $"Keep-alive failed: {e.Message}");
                }
            }
        }, ct);
    }

    /// <summary>
    /// Runs one step. The step gets its own token, cancelled when the step ends, so notification
    /// waiters it registered don't linger until their timeout after a failure.
    /// </summary>
    private async Task RunStepAsync(
        LivestreamState during, LivestreamState onFailure, CancellationToken ct, Func<CancellationToken, Task<LivestreamState>> step)
    {
        using var stepCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Error = null;
        SetState(during);
        try
        {
            SetState(await step(stepCts.Token));
        }
        catch (Exception e)
        {
            Error = e.Message;
            SetState(onFailure);
            throw;
        }
        finally
        {
            await stepCts.CancelAsync();
        }
    }

    private void RequireState(string action, params LivestreamState[] allowed)
    {
        if (!allowed.Contains(State))
            throw new InvalidOperationException($"Can't call {action} while the livestream is {State}.");
    }

    private void SetState(LivestreamState state)
    {
        State = state;
        Changed?.Invoke();
    }

    private static bool IsProvisioningFinished(EnumProvisioning state) =>
        state is not (EnumProvisioning.ProvisioningStarted or EnumProvisioning.ProvisioningUnknown or EnumProvisioning.ProvisioningNeverStarted);

    private static bool IsStreamFailure(EnumLiveStreamStatus state) =>
        state is EnumLiveStreamStatus.LiveStreamStateFailedStayOn or EnumLiveStreamStatus.LiveStreamStateUnavailable;

    private static void EnsureSuccess(EnumResultGeneric result, string what)
    {
        if (result != EnumResultGeneric.ResultSuccess)
            throw new GoProBleException($"The camera rejected {what} ({result}).");
    }

    private static void EnsureStatus(NotifyLiveStreamStatus status, EnumLiveStreamStatus expected)
    {
        if (status.LiveStreamStatus != expected)
            throw new GoProBleException(
                $"The livestream did not reach {expected}: the camera reported {status.LiveStreamStatus} ({status.LiveStreamError}).");
    }

    public async ValueTask DisposeAsync()
    {
        _client.MessageReceived -= OnMessageReceived;
        _client.Disconnected -= OnDisconnected;
        if (_keepAliveCts is not null)
        {
            await _keepAliveCts.CancelAsync();
            try { if (_keepAliveLoop is not null) await _keepAliveLoop; }
            catch (OperationCanceledException) { }
            _keepAliveCts.Dispose();
        }
        await _client.DisposeAsync();
    }
}
