
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class VideoFileCRUD : Repository<VideoFileData>
{
    // Get all video files belonging to a motion
    public async Task<List<VideoFileData>> GetFilesByMotionAsync(
        int motionId)
    {
        return await FindAsync(f => f.Motion_ID == motionId);
    }

    // Get all video files belonging to a session
    public async Task<List<VideoFileData>> GetFilesBySessionAsync(
        int sessionId)
    {
        return await FindAsync(
            f => f.Motion.Session_ID == sessionId);
    }

    // Get all video files belonging to a player
    public async Task<List<VideoFileData>> GetFilesByPlayerAsync(
        int playerId)
    {
        return await FindAsync(
            f => f.Motion.Session.Player_ID == playerId);
    }

    // Get videos by file type
    public async Task<List<VideoFileData>> GetFilesByTypeAsync(
        string fileType)
    {
        return await FindAsync(f => f.FileType == fileType);
    }

    // Get videos matching a file path
    public async Task<List<VideoFileData>> GetFilesByPathAsync(
        string filePath)
    {
        return await FindAsync(f => f.FilePath == filePath);
    }

    // Get videos with a specific resolution
    public async Task<List<VideoFileData>> GetVideosByResolutionAsync(
        int width, int height)
    {
        return await FindAsync(f =>
            f.resolutionWidth == width &&
            f.resolutionHeight == height);
    }

    // Get videos within a frame rate range
    public async Task<List<VideoFileData>> GetVideosByFrameRateAsync(
        double minFps, double maxFps)
    {
        return await FindAsync(f =>
            f.FrameRate >= minFps &&
            f.FrameRate <= maxFps);
    }

    // Get videos within a duration range
    public async Task<List<VideoFileData>> GetVideosByDurationAsync(
        double minSeconds, double maxSeconds)
    {
        return await FindAsync(f =>
            f.Length_s >= minSeconds &&
            f.Length_s <= maxSeconds);
    }

    // Get total video file storage usage in KB
    public async Task<double> GetTotalStorageAsync()
    {
        using var context = new SeniorDesignContext();

        return await context.VideoFiles
            .SumAsync(f => f.Size_KB);
    }

    // Get total video duration in seconds
    public async Task<double> GetTotalDurationAsync()
    {
        using var context = new SeniorDesignContext();

        return await context.VideoFiles
            .SumAsync(f => f.Length_s);
    }

    // Update a video's stored path
    public async Task<bool> UpdateFilePathAsync(
        int fileId, string newPath)
    {
        using var context = new SeniorDesignContext();

        var file = await context.VideoFiles.FindAsync(fileId);

        if (file == null)
            return false;

        file.FilePath = newPath;

        await context.SaveChangesAsync();

        return true;
    }
}
