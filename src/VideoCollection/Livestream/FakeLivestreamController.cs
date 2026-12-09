using OpenGopro;

namespace SeniorDesign.src.VideoCollection.Livestream;

/// <summary>
/// A livestream controller with no camera behind it, for demos and UI tests. Steps take <see cref="StepDelay"/>
/// and report the same states and camera status a real HERO10 would. Turn it on with COURTSIDE_FAKE_LIVESTREAM=1.
/// </summary>
public sealed class FakeLivestreamController : ILivestreamController
{
    public TimeSpan StepDelay { get; init; } = TimeSpan.FromMilliseconds(700);

    /// <summary>Set to make the next call fail with this message, as the real camera would.</summary>
    public string? FailNextStepWith { get; set; }

    /// <summary>Whether the simulated camera reports saving to SD while streaming.</summary>
    public bool ReportsSavingToSd { get; set; } = true;

    public LivestreamState State { get; private set; } = LivestreamState.Disconnected;
    public LivestreamStatus? CameraStatus { get; private set; }
    public string? Error { get; private set; }
    public LivestreamOptions? LastOptions { get; private set; }

    public event Action? Changed;

    /// <summary>Raised after the simulated stream stops, like a new clip being finalized on the SD card.</summary>
    public event Action? StreamStopped;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (State != LivestreamState.Disconnected) return;
        await StepAsync(LivestreamState.Connecting, LivestreamState.Connected, LivestreamState.Disconnected, ct);
        CameraStatus = LivestreamStatus.Idle with { CanSaveToSd = true, CameraMinBitrateKbps = 800, CameraMaxBitrateKbps = 8000 };
        Changed?.Invoke();
    }

    public Task JoinWifiAsync(string ssid, string password, CancellationToken ct = default) =>
        StepAsync(LivestreamState.JoiningWifi, LivestreamState.WifiReady, LivestreamState.Connected, ct);

    public async Task StartAsync(LivestreamOptions options, CancellationToken ct = default)
    {
        if (State != LivestreamState.WifiReady)
            throw new InvalidOperationException($"Can't call StartAsync while the livestream is {State}.");
        options.Validate();
        LastOptions = options;

        await StepAsync(LivestreamState.Configuring, LivestreamState.Starting, LivestreamState.WifiReady, ct);
        await StepAsync(LivestreamState.Starting, LivestreamState.Streaming, LivestreamState.WifiReady, ct);
        CameraStatus = CameraStatus! with
        {
            State = EnumLiveStreamStatus.LiveStreamStateStreaming,
            IsSavingToSd = options.SaveToSdCard && ReportsSavingToSd,
            BitrateKbps = options.StartingBitrateKbps,
        };
        Changed?.Invoke();
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        await StepAsync(LivestreamState.Stopping, LivestreamState.WifiReady, LivestreamState.Streaming, ct);
        CameraStatus = CameraStatus! with { State = EnumLiveStreamStatus.LiveStreamStateCompleteStayOn, IsSavingToSd = false };
        Changed?.Invoke();
        StreamStopped?.Invoke();
    }

    /// <summary>Simulates the camera dropping the stream (for example the Wi-Fi link failing).</summary>
    public void SimulateStreamFailure(EnumLiveStreamError error = EnumLiveStreamError.LiveStreamErrorNetwork)
    {
        CameraStatus = CameraStatus! with { State = EnumLiveStreamStatus.LiveStreamStateFailedStayOn, Error = error, IsSavingToSd = false };
        Error = $"The livestream stopped: {error}.";
        State = LivestreamState.WifiReady;
        Changed?.Invoke();
    }

    private async Task StepAsync(LivestreamState during, LivestreamState after, LivestreamState onFailure, CancellationToken ct)
    {
        Error = null;
        Set(during);
        if (StepDelay > TimeSpan.Zero) await Task.Delay(StepDelay, ct);

        if (FailNextStepWith is { } message)
        {
            FailNextStepWith = null;
            Error = message;
            Set(onFailure);
            throw new InvalidOperationException(message);
        }
        Set(after);
    }

    private void Set(LivestreamState state)
    {
        State = state;
        Changed?.Invoke();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>A stream server with no MediaMTX behind it. Reports bytes arriving while <c>isPublishing</c> is true.</summary>
public sealed class FakeStreamServer : IStreamServer
{
    private readonly Func<bool> _isPublishing;
    private readonly TimeProvider _time;
    private long _bytes;
    private DateTimeOffset _lastPoll;

    public FakeStreamServer(Func<bool> isPublishing, TimeProvider? time = null)
    {
        _isPublishing = isPublishing;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Simulated incoming data rate. 6000 Kbps by default, the default starting bitrate.</summary>
    public long BytesPerSecond { get; init; } = 750_000;

    /// <summary>Makes the server act as if no video arrives even while the camera says it's streaming.</summary>
    public bool DropIncomingStream { get; set; }

    public bool IsRunning { get; private set; }
    public LivestreamEndpoints Endpoints { get; } = LivestreamEndpoints.ForMediaMtx("192.168.137.1");
    public string? PreviewPageUrl => null;

    public Task StartAsync(CancellationToken ct = default)
    {
        IsRunning = true;
        _lastPoll = _time.GetUtcNow();
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        IsRunning = false;
        return Task.CompletedTask;
    }

    public Task<StreamServerStats?> GetStatsAsync(CancellationToken ct = default)
    {
        var now = _time.GetUtcNow();
        var receiving = IsRunning && _isPublishing() && !DropIncomingStream;
        // At least one byte per poll so a fast poll interval still shows data growing.
        if (receiving) _bytes += Math.Max(1, (long)((now - _lastPoll).TotalSeconds * BytesPerSecond));
        _lastPoll = now;
        return Task.FromResult<StreamServerStats?>(new StreamServerStats(receiving, _bytes, receiving ? 1 : 0));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>
/// A camera SD card for the simulated livestream: each <see cref="AddRecording"/> adds a clip that downloads as
/// <c>sampleClipPath</c>. Wire it to <see cref="FakeLivestreamController.StreamStopped"/>.
/// </summary>
public sealed class SimulatedSdCard : ICameraController
{
    private readonly string _sampleClipPath;
    private readonly List<ClipInfo> _clips = new();
    private readonly object _gate = new();
    private int _counter;

    public SimulatedSdCard(string sampleClipPath) => _sampleClipPath = sampleClipPath;

    public bool IsRecording => false;

    public void AddRecording()
    {
        lock (_gate) _clips.Add(new ClipInfo("100GOPRO", $"GX01{++_counter:D4}.MP4"));
    }

    public Task ConnectAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task StartRecordingAsync(CancellationToken ct = default) => throw new NotSupportedException();
    public Task StopRecordingAsync(CancellationToken ct = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<ClipInfo>> ListClipsAsync(CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<ClipInfo>>(_clips.ToList());
    }

    public Task DownloadClipAsync(ClipInfo clip, string destinationPath, CancellationToken ct = default)
    {
        File.Copy(_sampleClipPath, destinationPath, overwrite: true);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
