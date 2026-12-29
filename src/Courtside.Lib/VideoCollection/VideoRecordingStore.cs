using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data;
using SeniorDesign.Data.Entities;
using SeniorDesign.Data.Repositories;

namespace SeniorDesign.VideoCollection;

public sealed class VideoRecordingStore(
    IDbContextFactory<SeniorDesignContext> contextFactory,
    SettingsRepository settingsRepository,
    PlayerRepository playerRepository,
    ThresholdRepository thresholdRepository,
    SessionRepository sessionRepository,
    MotionRepository motionRepository,
    VideoFileRepository videoFileRepository) : IRecordedVideoStore
{
    public async Task SaveVideoAsync(RecordedVideoMetadata video, CancellationToken ct = default)
    {
        var settings = (await settingsRepository.GetAllAsync()).FirstOrDefault()
            ?? await settingsRepository.CreateAsync(new SettingsData
            {
                BeepStyle = "Default",
                UnitSystem = "Metric",
            });

        var player = (await playerRepository.GetAllAsync()).FirstOrDefault()
            ?? await playerRepository.CreateAsync(new PlayerData
            {
                Name = "Default Player",
                Age = 0,
                Height = 0,
                Sex = "Unspecified",
                Settings_ID = settings.Setting_ID,
            });

        var threshold = (await thresholdRepository.GetAllAsync()).FirstOrDefault()
            ?? await thresholdRepository.CreateAsync(new ThresholdData());

        var session = await sessionRepository.CreateAsync(new SessionData
        {
            Type = "Observation",
            Description = "Recorded from Observation page",
            Duration_s = video.LengthSeconds,
            Date = video.RecordedAtUtc,
            Player_ID = player.Player_ID,
            Threshold_ID = threshold.Threshold_ID,
        });

        var motion = await motionRepository.CreateAsync(new MotionData
        {
            Session_ID = session.Session_ID,
        });

        await videoFileRepository.CreateAsync(new VideoFileData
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
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        return await context.VideoFiles
            .AsNoTracking()
            .OrderByDescending(v => v.File_ID)
            .Select(v => v.FilePath)
            .FirstOrDefaultAsync(ct);
    }
}
