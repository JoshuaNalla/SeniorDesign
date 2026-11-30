
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class SensorFileCRUD : Repository<SensorFileData>
{
    // Get all sensor files belonging to a motion
    public async Task<List<SensorFileData>> GetFilesByMotionAsync(
        int motionId)
    {
        return await FindAsync(f => f.Motion_ID == motionId);
    }

    // Get all sensor files belonging to a session
    public async Task<List<SensorFileData>> GetFilesBySessionAsync(
        int sessionId)
    {
        return await FindAsync(
            f => f.Motion.Session_ID == sessionId);
    }

    // Get all sensor files belonging to a player
    public async Task<List<SensorFileData>> GetFilesByPlayerAsync(
        int playerId)
    {
        return await FindAsync(
            f => f.Motion.Session.Player_ID == playerId);
    }

    // Get sensor files by file type
    public async Task<List<SensorFileData>> GetFilesByTypeAsync(
        string fileType)
    {
        return await FindAsync(f => f.FileType == fileType);
    }

    // Get sensor files matching a file path
    public async Task<List<SensorFileData>> GetFilesByPathAsync(
        string filePath)
    {
        return await FindAsync(f => f.FilePath == filePath);
    }

    // Get total sensor file storage usage in KB
    public async Task<double> GetTotalStorageAsync()
    {
        using var context = new SeniorDesignContext();

        return await context.SensorFiles
            .SumAsync(f => f.Size_KB);
    }

    // Update a sensor file's stored path
    public async Task<bool> UpdateFilePathAsync(
        int fileId, string newPath)
    {
        using var context = new SeniorDesignContext();

        var file = await context.SensorFiles.FindAsync(fileId);

        if (file == null)
            return false;

        file.FilePath = newPath;

        await context.SaveChangesAsync();

        return true;
    }
}
