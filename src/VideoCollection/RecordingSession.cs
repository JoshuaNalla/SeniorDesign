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
/// new clip on the SD card and download it. Registered as a singleton so the state survives
/// switching pages.
/// </summary>
public sealed class RecordingSession
{
    private readonly ICameraController _camera;
    private readonly VideoStorage _storage;
    private readonly TimeProvider _time;
    private HashSet<ClipInfo> _clipsBeforeStart = new();

    // How long to wait for the camera to finish writing the clip and list it after stopping.
    public int NewClipPollAttempts { get; init; } = 20;
    public TimeSpan NewClipPollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    public RecordingSession(ICameraController camera, VideoStorage storage, TimeProvider? time = null)
    {
        _camera = camera;
        _storage = storage;
        _time = time ?? TimeProvider.System;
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

        SetState(RecordingState.Saving);
        try
        {
            var clip = await WaitForNewClipAsync(ct)
                ?? throw new InvalidOperationException("The camera did not list a new clip after stopping.");

            // Prefix with the start time so clips with reused camera names don't overwrite each other.
            var fileName = $"{StartedAt!.Value.ToLocalTime():yyyyMMdd_HHmmss}_{clip.FileName}";
            Directory.CreateDirectory(_storage.Folder);
            await _camera.DownloadClipAsync(clip, _storage.PathFor(fileName), ct);

            SavedFileName = fileName;
            SetState(RecordingState.Saved);
        }
        catch (Exception e)
        {
            Fail($"Recording stopped, but the video could not be saved: {e.Message}", RecordingState.Idle);
        }
    }

    private async Task<ClipInfo?> WaitForNewClipAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < NewClipPollAttempts; attempt++)
        {
            if (attempt > 0) await Task.Delay(NewClipPollInterval, _time, ct);

            var newClips = (await _camera.ListClipsAsync(ct)).Where(c => !_clipsBeforeStart.Contains(c)).ToList();
            if (newClips.Count > 0)
                return newClips.OrderBy(c => c.Directory).ThenBy(c => c.FileName).Last();
        }
        return null;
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
