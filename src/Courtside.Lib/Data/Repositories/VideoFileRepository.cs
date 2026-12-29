using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class VideoFileRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<VideoFileData>(contextFactory)
{
    public Task<List<VideoFileData>> GetFilesByMotionAsync(int motionId) =>
        FindAsync(f => f.Motion_ID == motionId);

    public Task<List<VideoFileData>> GetFilesBySessionAsync(int sessionId) =>
        FindAsync(f => f.Motion.Session_ID == sessionId);

    public Task<List<VideoFileData>> GetFilesByPlayerAsync(int playerId) =>
        FindAsync(f => f.Motion.Session.Player_ID == playerId);

    public Task<List<VideoFileData>> GetFilesByTypeAsync(string fileType) =>
        FindAsync(f => f.FileType == fileType);

    public Task<List<VideoFileData>> GetFilesByPathAsync(string filePath) =>
        FindAsync(f => f.FilePath == filePath);

    public Task<List<VideoFileData>> GetVideosByResolutionAsync(int width, int height) =>
        FindAsync(f => f.resolutionWidth == width && f.resolutionHeight == height);

    public Task<List<VideoFileData>> GetVideosByFrameRateAsync(double minFps, double maxFps) =>
        FindAsync(f => f.FrameRate >= minFps && f.FrameRate <= maxFps);

    public Task<List<VideoFileData>> GetVideosByDurationAsync(double minSeconds, double maxSeconds) =>
        FindAsync(f => f.Length_s >= minSeconds && f.Length_s <= maxSeconds);

    public async Task<double> GetTotalDurationAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.VideoFiles.SumAsync(f => f.Length_s);
    }

    public async Task<bool> UpdateFilePathAsync(int fileId, string newPath)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var file = await context.VideoFiles.FindAsync(fileId);
        if (file == null)
            return false;

        file.FilePath = newPath;
        await context.SaveChangesAsync();
        return true;
    }
}
