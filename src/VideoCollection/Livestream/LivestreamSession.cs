using System.Net;

namespace SeniorDesign.src.VideoCollection.Livestream;

public enum LivestreamPhase
{
    Idle,
    StartingServer,     // launching MediaMTX
    ConnectingCamera,   // BLE connect and pairing
    JoiningWifi,
    StartingStream,     // sending stream settings, waiting for the camera to go live
    Live,
    Stopping,
    CheckingRecording,  // looking for the SD copy over USB and downloading it
    Finished,
}

public enum CheckResult { NotRun, Pending, Passed, Failed, Skipped }

/// <summary>One thing the session verifies, with a sentence saying what was found.</summary>
public sealed record LivestreamCheck(CheckResult Result, string Detail)
{
    public static LivestreamCheck NotRun { get; } = new(CheckResult.NotRun, "");
}

/// <summary>
/// One livestream run for the Livestream page: start the server, connect the camera, join Wi-Fi, go live,
/// then stop. It also verifies, separately from what the camera claims, that both halves worked:
///   StreamCheck     the server is receiving video (bytes arriving at MediaMTX)
///   SdSavingCheck   the camera reports it is writing the stream to its SD card
///   SdClipCheck     after stopping, a new clip is on the SD card (read over USB) and downloads
/// Registered as a singleton so the state survives switching pages.
/// </summary>
public sealed class LivestreamSession : IAsyncDisposable
{
    private readonly ILivestreamController _camera;
    private readonly IStreamServer _server;
    private readonly ICameraController? _usbCamera;
    private readonly VideoStorage _storage;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _monitorCts;
    private Task? _monitor;
    private HashSet<ClipInfo>? _clipsBeforeStart;
    private long _firstBytesSeen = -1;

    /// <param name="usbCamera">
    /// The GoPro's USB (HTTP) connection, used to find the SD copy after stopping. Null if no USB cable is set up;
    /// the SD clip check is then skipped and only the camera's own report is checked.
    /// </param>
    public LivestreamSession(
        ILivestreamController camera,
        IStreamServer server,
        ICameraController? usbCamera,
        VideoStorage storage,
        TimeProvider? time = null)
    {
        _camera = camera;
        _server = server;
        _usbCamera = usbCamera;
        _storage = storage;
        _time = time ?? TimeProvider.System;
        _camera.Changed += OnCameraChanged;
    }

    /// <summary>True when running against the simulated camera, so the UI can say so.</summary>
    public bool IsSimulated { get; init; }

    /// <summary>Builds the stream settings for the server's publish URL. Defaults to <see cref="LivestreamOptions"/>' defaults.</summary>
    public Func<string, LivestreamOptions> OptionsFor { get; init; } = url => new LivestreamOptions(url);

    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>How long after going live the camera has to report saving to SD before the check fails.</summary>
    public TimeSpan SdConfirmTimeout { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>How long after going live video has to reach the server before the check fails.</summary>
    public TimeSpan StreamConfirmTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public int NewClipPollAttempts { get; init; } = 40;
    public TimeSpan NewClipPollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    public LivestreamPhase Phase { get; private set; } = LivestreamPhase.Idle;
    public string? Error { get; private set; }
    public DateTimeOffset? LiveSince { get; private set; }
    public StreamServerStats? ServerStats { get; private set; }
    public LivestreamStatus? CameraStatus => _camera.CameraStatus;
    public LivestreamState CameraState => _camera.State;

    public LivestreamCheck StreamCheck { get; private set; } = LivestreamCheck.NotRun;
    public LivestreamCheck SdSavingCheck { get; private set; } = LivestreamCheck.NotRun;
    public LivestreamCheck SdClipCheck { get; private set; } = LivestreamCheck.NotRun;

    /// <summary>The SD copy downloaded after stopping, if the clip check passed.</summary>
    public string? SavedFileName { get; private set; }
    public string? SavedFileUrl => SavedFileName is null ? null : _storage.UrlFor(SavedFileName);
    public string? SavedFilePath => SavedFileName is null ? null : _storage.PathFor(SavedFileName);

    /// <summary>The page the UI can embed to watch the stream, while live.</summary>
    public string? PreviewPageUrl => Phase == LivestreamPhase.Live ? _server.PreviewPageUrl : null;

    /// <summary>The RTSP URL the ball tracker reads, while the server runs.</summary>
    public string? ReadUrl => _server.IsRunning ? _server.Endpoints.ReadUrl : null;

    public bool CanStart => Phase is LivestreamPhase.Idle or LivestreamPhase.Finished;
    public bool CanStop => Phase == LivestreamPhase.Live;

    public DateTimeOffset? LiveEndedAt { get; private set; }

    /// <summary>How long the stream has been (or was) live.</summary>
    public TimeSpan Elapsed => LiveSince is not { } since ? TimeSpan.Zero
        : Phase == LivestreamPhase.Live ? _time.GetUtcNow() - since
        : LiveEndedAt is { } ended ? ended - since
        : TimeSpan.Zero;

    /// <summary>Raised whenever anything shown on the page changes. May fire on a background thread.</summary>
    public event Action? Changed;

    public async Task StartAsync(string ssid, string password, CancellationToken ct = default)
    {
        if (!CanStart) return;

        Error = null;
        LiveSince = LiveEndedAt = null;
        SavedFileName = null;
        ServerStats = null;
        _firstBytesSeen = -1;
        StreamCheck = SdSavingCheck = SdClipCheck = LivestreamCheck.NotRun;

        try
        {
            SetPhase(LivestreamPhase.StartingServer);
            await _server.StartAsync(ct);

            SetPhase(LivestreamPhase.ConnectingCamera);
            await _camera.ConnectAsync(ct);
            await SnapshotSdCardAsync(ct);

            if (_camera.State != LivestreamState.WifiReady)
            {
                SetPhase(LivestreamPhase.JoiningWifi);
                await _camera.JoinWifiAsync(ssid, password, ct);
            }

            SetPhase(LivestreamPhase.StartingStream);
            var options = OptionsFor(_server.Endpoints.PublishUrl);
            await _camera.StartAsync(options, ct);

            LiveSince = _time.GetUtcNow();
            StreamCheck = new(CheckResult.Pending, "Waiting for video to reach the stream server…");
            SdSavingCheck = options.SaveToSdCard
                ? new(CheckResult.Pending, "Waiting for the camera to report it is saving to the SD card…")
                : new(CheckResult.Skipped, "Saving to the SD card is turned off for this stream.");
            SetPhase(LivestreamPhase.Live);
            StartMonitor();
        }
        catch (Exception e)
        {
            Error = e.Message;
            SetPhase(LivestreamPhase.Idle);
        }
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (!CanStop) return;

        SetPhase(LivestreamPhase.Stopping);
        await StopMonitorAsync();
        await UpdateChecksAsync(ct, final: true);

        try
        {
            await _camera.StopAsync(ct);
        }
        catch (Exception e)
        {
            Error = $"Could not stop the livestream: {e.Message}";
            SetPhase(LivestreamPhase.Live);
            StartMonitor();
            return;
        }

        LiveEndedAt = _time.GetUtcNow();
        SetPhase(LivestreamPhase.CheckingRecording);
        await CheckSdClipAsync(ct);
        SetPhase(LivestreamPhase.Finished);
    }

    private async Task SnapshotSdCardAsync(CancellationToken ct)
    {
        _clipsBeforeStart = null;
        if (_usbCamera is null)
        {
            SdClipCheck = new(CheckResult.Skipped,
                "No USB connection to the camera, so the SD card can't be read. Plug in USB and set COURTSIDE_GOPRO_SERIAL to check it.");
            return;
        }

        try
        {
            await _usbCamera.ConnectAsync(ct);
            _clipsBeforeStart = (await _usbCamera.ListClipsAsync(ct)).ToHashSet();
            SdClipCheck = new(CheckResult.Pending, $"{_clipsBeforeStart.Count} clips on the SD card before streaming. Checking again after stopping.");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            SdClipCheck = new(CheckResult.Skipped, $"Couldn't read the SD card over USB ({e.Message}).");
        }
    }

    private async Task CheckSdClipAsync(CancellationToken ct)
    {
        if (_usbCamera is null || _clipsBeforeStart is null) return;

        SdClipCheck = new(CheckResult.Pending, "Looking for the new clip on the SD card…");
        Changed?.Invoke();
        try
        {
            var clip = await WaitForNewClipAsync(ct);
            if (clip is null)
            {
                SdClipCheck = new(CheckResult.Failed, "No new clip appeared on the SD card after the stream stopped.");
                return;
            }

            var fileName = $"{LiveSince!.Value.ToLocalTime():yyyyMMdd_HHmmss}_live_{clip.FileName}";
            Directory.CreateDirectory(_storage.Folder);
            await DownloadWithRetryAsync(clip, _storage.PathFor(fileName), ct);

            var sizeMb = new FileInfo(_storage.PathFor(fileName)).Length / 1_048_576.0;
            SavedFileName = fileName;
            SdClipCheck = new(CheckResult.Passed, $"Found {clip.Directory}/{clip.FileName} on the SD card and downloaded it ({sizeMb:0.0} MB).");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            SdClipCheck = new(CheckResult.Failed, $"Couldn't get the SD copy: {e.Message}");
        }
    }

    private async Task<ClipInfo?> WaitForNewClipAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < NewClipPollAttempts; attempt++)
        {
            if (attempt > 0) await Task.Delay(NewClipPollInterval, _time, ct);
            try
            {
                var clips = await _usbCamera!.ListClipsAsync(ct);
                var added = clips.Where(c => !_clipsBeforeStart!.Contains(c)).ToList();
                if (added.Count > 0) return added.OrderBy(c => c.Directory).ThenBy(c => c.FileName).Last();
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                // 503 while the camera finalizes the file. Try again.
            }
        }
        return null;
    }

    private async Task DownloadWithRetryAsync(ClipInfo clip, string path, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _usbCamera!.DownloadClipAsync(clip, path, ct);
                return;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable && attempt + 1 < NewClipPollAttempts)
            {
                await Task.Delay(NewClipPollInterval, _time, ct);
            }
        }
    }

    private void StartMonitor()
    {
        _monitorCts = new CancellationTokenSource();
        var ct = _monitorCts.Token;
        _monitor = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                await UpdateChecksAsync(ct, final: false);
                Changed?.Invoke();   // also ticks the elapsed timer
                await Task.Delay(PollInterval, _time, ct);
            }
        }, ct);
    }

    private async Task StopMonitorAsync()
    {
        if (_monitorCts is null) return;
        await _monitorCts.CancelAsync();
        try { if (_monitor is not null) await _monitor; }
        catch (OperationCanceledException) { }
        _monitorCts.Dispose();
        _monitorCts = null;
        _monitor = null;
    }

    /// <summary>Polls the server and the camera's status and settles the pending checks.</summary>
    private async Task UpdateChecksAsync(CancellationToken ct, bool final)
    {
        var liveFor = LiveSince is { } since ? _time.GetUtcNow() - since : TimeSpan.Zero;

        if (StreamCheck.Result == CheckResult.Pending)
        {
            ServerStats = await _server.GetStatsAsync(ct);
            if (ServerStats is { IsReceiving: true, BytesReceived: > 0 } stats)
            {
                // Passed once the byte count has grown since the first reading: video is still flowing, not a stale count.
                if (_firstBytesSeen < 0) _firstBytesSeen = stats.BytesReceived;
                if (stats.BytesReceived > _firstBytesSeen || final)
                    StreamCheck = new(CheckResult.Passed, $"The stream server is receiving video ({stats.BytesReceived / 1_048_576.0:0.0} MB so far).");
            }
            if (StreamCheck.Result == CheckResult.Pending && (final || liveFor >= StreamConfirmTimeout))
                StreamCheck = new(CheckResult.Failed, ServerStats is null
                    ? "Couldn't ask the stream server for stats. Is MediaMTX running with its API on?"
                    : "The camera says it is streaming, but no video reached the stream server. Check the PC's address and firewall (port 1935).");
        }
        else if (StreamCheck.Result == CheckResult.Passed)
        {
            ServerStats = await _server.GetStatsAsync(ct) ?? ServerStats;
            if (ServerStats is { } s)
                StreamCheck = StreamCheck with { Detail = $"The stream server is receiving video ({s.BytesReceived / 1_048_576.0:0.0} MB so far)." };
        }

        if (SdSavingCheck.Result == CheckResult.Pending)
        {
            if (_camera.CameraStatus?.IsSavingToSd == true)
                SdSavingCheck = new(CheckResult.Passed, "The camera reports it is saving the stream to its SD card.");
            else if (final || liveFor >= SdConfirmTimeout)
                SdSavingCheck = new(CheckResult.Failed,
                    $"The camera hasn't reported saving to the SD card after {liveFor.TotalSeconds:0} s. Check the card is in and has space.");
        }
    }

    private void OnCameraChanged()
    {
        // The camera dropped the stream on its own (Wi-Fi lost, server closed the connection, BLE lost).
        if (Phase == LivestreamPhase.Live && _camera.State != LivestreamState.Streaming)
        {
            Error = _camera.Error ?? "The livestream ended unexpectedly.";
            LiveEndedAt = _time.GetUtcNow();
            Phase = LivestreamPhase.Finished;
            _ = StopMonitorAsync();
        }
        Changed?.Invoke();
    }

    private void SetPhase(LivestreamPhase phase)
    {
        Phase = phase;
        Changed?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _camera.Changed -= OnCameraChanged;
        await StopMonitorAsync();
        await _camera.DisposeAsync();
        await _server.DisposeAsync();
    }
}
