using Microsoft.EntityFrameworkCore;
using SeniorDesign.ORM;
using SeniorDesign.src.VideoCollection;

namespace SeniorDesign.Database;

/// <summary>
/// Persists recorded video clips into the SQLite database via the existing EF Core CRUD repositories.
/// </summary>
public sealed class VideoRecordingStore : IRecordedVideoStore
{
    private readonly SettingsCRUD _settingsCrud;
    private readonly PlayerCRUD _playerCrud;
    private readonly ThresholdCRUD _thresholdCrud;
    private readonly SessionCRUD _sessionCrud;
    private readonly MotionCRUD _motionCrud;
    private readonly VideoFileCRUD _videoFileCrud;

    public VideoRecordingStore(
        SettingsCRUD settingsCrud,
        PlayerCRUD playerCrud,
        ThresholdCRUD thresholdCrud,
        SessionCRUD sessionCrud,
        MotionCRUD motionCrud,
        VideoFileCRUD videoFileCrud)
    {
        _settingsCrud = settingsCrud;
        _playerCrud = playerCrud;
        _thresholdCrud = thresholdCrud;
        _sessionCrud = sessionCrud;
        _motionCrud = motionCrud;
        _videoFileCrud = videoFileCrud;
    }

    public async Task SaveVideoAsync(RecordedVideoMetadata video, CancellationToken ct = default)
    {
        var settings = (await _settingsCrud.GetAllAsync()).FirstOrDefault()
            ?? await _settingsCrud.CreateAsync(new SettingsData
            {
                BeepStyle = "Default",
                UnitSystem = "Metric",
            });

        var player = (await _playerCrud.GetAllAsync()).FirstOrDefault()
            ?? await _playerCrud.CreateAsync(new PlayerData
            {
                Name = "Default Player",
                Age = 0,
                Height = 0,
                Sex = "Unspecified",
                Settings_ID = settings.Setting_ID,
            });

        var threshold = (await _thresholdCrud.GetAllAsync()).FirstOrDefault()
            ?? await _thresholdCrud.CreateAsync(new ThresholdData());

        var session = await _sessionCrud.CreateAsync(new SessionData
        {
            Type = "Observation",
            Description = "Recorded from Observation page",
            Duration_s = video.LengthSeconds,
            Date = video.RecordedAtUtc,
            Player_ID = player.Player_ID,
            Threshold_ID = threshold.Threshold_ID,
        });

        var motion = await _motionCrud.CreateAsync(new MotionData
        {
            Session_ID = session.Session_ID,
        });

        await _videoFileCrud.CreateAsync(new VideoFileData
        {
            FilePath = video.FilePath,
            FileType = video.FileType,
            Size_KB = video.SizeKb,
            Length_s = video.LengthSeconds,
            resolutionWidth = video.ResolutionWidth,
            resolutionHeight = video.ResolutionHeight,
            FrameRate = video.FrameRate,
            Motion_ID = motion.Motion_ID,
        });
    }

    public async Task<string?> GetLatestVideoFilePathAsync(CancellationToken ct = default)
    {
        using var context = new SeniorDesignContext();

        return await context.VideoFiles
            .AsNoTracking()
            .OrderByDescending(v => v.File_ID)
            .Select(v => v.FilePath)
            .FirstOrDefaultAsync(ct);
    }
}
