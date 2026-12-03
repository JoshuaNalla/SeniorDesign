using System.Net;
using Emgu.CV;
using Emgu.CV.CvEnum;

namespace SeniorDesign.src.VideoCollection;

public enum RecordingState
{
    Idle,       // nothing recorded yet
    Starting,   // waiting for the camera to start
    Recording,  // camera is recording; the timer runs
    Stopping,   // waiting for the camera to stop
    Saving,     // copying the new clip from the camera to this computer
    Saved,      // the clip is on disk and can be played
}

/// <summary>
/// One start/stop recording flow, shared by the UI: start the camera, stop it, then find the
/// new clip on the SD card, download it, and persist its metadata to the database.
/// Registered as a singleton so the state survives switching pages.
/// </summary>
public sealed class RecordingSession
{
    private readonly ICameraController _camera;
    private readonly VideoStorage _storage;
    private readonly IRecordedVideoStore? _videoStore;
    private readonly TimeProvider _time;
    private HashSet<ClipInfo> _clipsBeforeStart = new();
    private bool _latestVideoLoaded;

    // How long to wait for the camera to finish writing the clip and list it after stopping.
    public int NewClipPollAttempts { get; init; } = 40;
    public TimeSpan NewClipPollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    public RecordingSession(
        ICameraController camera,
        VideoStorage storage,
        TimeProvider? time = null,
        IRecordedVideoStore? videoStore = null)
    {
        _camera = camera;
        _storage = storage;
        _time = time ?? TimeProvider.System;
        _videoStore = videoStore;
    }

    public RecordingState State { get; private set; } = RecordingState.Idle;
    public DateTimeOffset? StartedAt { get; private set; }
    public string? Error { get; private set; }

    /// <summary>The clip saved by the last recording, if any.</summary>
    public string? SavedFileName { get; private set; }
    public string? SavedFilePath => SavedFileName is null ? null : _storage.PathFor(SavedFileName);
    public string? SavedFileUrl => SavedFileName is null ? null : _storage.UrlFor(SavedFileName);

    public bool CanStart => State is RecordingState.Idle or RecordingState.Saved;
    public bool CanStop => State == RecordingState.Recording;

    public TimeSpan Elapsed =>
        State == RecordingState.Recording && StartedAt is { } start ? _time.GetUtcNow() - start : TimeSpan.Zero;

    /// <summary>Raised whenever State, Error or the saved clip changes.</summary>
    public event Action? Changed;

    /// <summary>
    /// Restores the most recently saved video from the database if nothing has been recorded
    /// in this app session yet and the file still exists in local video storage.
    /// </summary>
    public async Task LoadLatestSavedVideoAsync(CancellationToken ct = default)
    {
        if (_latestVideoLoaded || _videoStore is null || SavedFileName is not null || State != RecordingState.Idle)
            return;

        _latestVideoLoaded = true;
        try
        {
            var latestPath = await _videoStore.GetLatestVideoFilePathAsync(ct);
            if (string.IsNullOrWhiteSpace(latestPath) || !File.Exists(latestPath))
                return;

            var fileName = Path.GetFileName(latestPath);
            if (string.IsNullOrWhiteSpace(fileName))
                return;

            // Ensure the file is inside the virtual-host folder so the WebView can play it.
            var expectedPath = Path.GetFullPath(_storage.PathFor(fileName));
            if (!string.Equals(Path.GetFullPath(latestPath), expectedPath, StringComparison.OrdinalIgnoreCase))
                return;

            SavedFileName = fileName;
            SetState(RecordingState.Saved);
        }
        catch
        {
            // Non-fatal: the UI simply starts without a preloaded clip.
        }
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (!CanStart) return;

        Error = null;
        SetState(RecordingState.Starting);
        try
        {
            await _camera.ConnectAsync(ct);
            // Remember what is already on the SD card so the new clip can be found after stopping.
            _clipsBeforeStart = (await _camera.ListClipsAsync(ct)).ToHashSet();
            await _camera.StartRecordingAsync(ct);

            SavedFileName = null;
            StartedAt = _time.GetUtcNow();
            SetState(RecordingState.Recording);
        }
        catch (Exception e)
        {
            Fail($"Could not start recording: {e.Message}", SavedFileName is null ? RecordingState.Idle : RecordingState.Saved);
        }
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (!CanStop) return;

        Error = null;
        SetState(RecordingState.Stopping);
        try
        {
            await _camera.StopRecordingAsync(ct);
        }
        catch (Exception e)
        {
            // If the camera is still recording, let the user press Stop again.
            Fail($"Could not stop recording: {e.Message}",
                _camera.IsRecording ? RecordingState.Recording : RecordingState.Idle);
            return;
        }

        var stoppedAt = _time.GetUtcNow();
        var fallbackLengthSeconds = StartedAt is { } start ? Math.Max(0, (stoppedAt - start).TotalSeconds) : 0;

        SetState(RecordingState.Saving);
        try
        {
            var clip = await WaitForNewClipAsync(ct)
                ?? throw new InvalidOperationException("The camera did not list a new clip after stopping.");

            // Prefix with the start time so clips with reused camera names don't overwrite each other.
            var fileName = $"{StartedAt!.Value.ToLocalTime():yyyyMMdd_HHmmss}_{clip.FileName}";
            Directory.CreateDirectory(_storage.Folder);
            var savedPath = _storage.PathFor(fileName);
            await DownloadClipWithRetryAsync(clip, savedPath, ct);

            if (_videoStore is not null)
            {
                var metadata = ReadVideoMetadata(savedPath, fallbackLengthSeconds, StartedAt.Value.UtcDateTime);
                await _videoStore.SaveVideoAsync(metadata, ct);
            }

            SavedFileName = fileName;
            _latestVideoLoaded = true;
            SetState(RecordingState.Saved);
        }
        catch (Exception e)
        {
            Fail($"Recording stopped, but the video could not be saved: {e.Message}", RecordingState.Idle);
        }
    }

    private async Task<ClipInfo?> WaitForNewClipAsync(CancellationToken ct)
    {
        HttpRequestException? lastBusyError = null;
        for (var attempt = 0; attempt < NewClipPollAttempts; attempt++)
        {
            if (attempt > 0) await Task.Delay(NewClipPollInterval, _time, ct);

            IReadOnlyList<ClipInfo> clips;
            try
            {
                clips = await _camera.ListClipsAsync(ct);
                lastBusyError = null;
            }
            catch (HttpRequestException ex) when (IsCameraBusy(ex))
            {
                // GoPro returns 503 Service Unavailable while finalizing the MP4 after shutter/stop.
                lastBusyError = ex;
                continue;
            }

            var newClips = clips.Where(c => !_clipsBeforeStart.Contains(c)).ToList();
            if (newClips.Count > 0)
                return newClips.OrderBy(c => c.Directory).ThenBy(c => c.FileName).Last();
        }

        if (lastBusyError is not null)
            throw new InvalidOperationException("The camera stayed busy (503) after stopping recording.", lastBusyError);

        return null;
    }

    private async Task DownloadClipWithRetryAsync(ClipInfo clip, string destinationPath, CancellationToken ct)
    {
        for (var attempt = 0; attempt < NewClipPollAttempts; attempt++)
        {
            if (attempt > 0) await Task.Delay(NewClipPollInterval, _time, ct);

            try
            {
                await _camera.DownloadClipAsync(clip, destinationPath, ct);
                return;
            }
            catch (HttpRequestException ex) when (IsCameraBusy(ex) && attempt + 1 < NewClipPollAttempts)
            {
                // Retry if the camera is still momentarily busy right after listing the clip.
            }
        }
    }

    private static bool IsCameraBusy(HttpRequestException ex) =>
        ex.StatusCode == HttpStatusCode.ServiceUnavailable;

    private static RecordedVideoMetadata ReadVideoMetadata(string filePath, double fallbackLengthSeconds, DateTime recordedAtUtc)
    {
        var sizeKb = File.Exists(filePath) ? new FileInfo(filePath).Length / 1024.0 : 0;
        var fileType = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
        if (string.IsNullOrEmpty(fileType))
            fileType = "MP4";

        int width = 0;
        int height = 0;
        double fps = 0;
        double lengthSeconds = fallbackLengthSeconds;

        try
        {
            using var capture = new VideoCapture(filePath);
            if (capture.IsOpened)
            {
                width = (int)Math.Round(capture.Get(CapProp.FrameWidth));
                height = (int)Math.Round(capture.Get(CapProp.FrameHeight));
                fps = capture.Get(CapProp.Fps);
                var frameCount = capture.Get(CapProp.FrameCount);
                if (fps > 0 && frameCount > 0)
                    lengthSeconds = frameCount / fps;
            }
        }
        catch
        {
            // Keep fallback values if OpenCV cannot probe the file (e.g. dummy clips in unit tests).
        }

        return new RecordedVideoMetadata(
            FilePath: filePath,
            FileType: fileType,
            SizeKb: sizeKb,
            LengthSeconds: lengthSeconds,
            ResolutionWidth: width,
            ResolutionHeight: height,
            FrameRate: fps,
            RecordedAtUtc: recordedAtUtc);
    }

    private void Fail(string message, RecordingState next)
    {
        Error = message;
        SetState(next);
    }

    private void SetState(RecordingState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
