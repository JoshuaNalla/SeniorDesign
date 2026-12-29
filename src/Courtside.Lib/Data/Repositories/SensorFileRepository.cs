using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class SensorFileRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<SensorFileData>(contextFactory)
{
    public Task<List<SensorFileData>> GetFilesByMotionAsync(int motionId) =>
        FindAsync(f => f.Motion_ID == motionId);

    public Task<List<SensorFileData>> GetFilesBySessionAsync(int sessionId) =>
        FindAsync(f => f.Motion.Session_ID == sessionId);

    public Task<List<SensorFileData>> GetFilesByPlayerAsync(int playerId) =>
        FindAsync(f => f.Motion.Session.Player_ID == playerId);

    public Task<List<SensorFileData>> GetFilesByTypeAsync(string fileType) =>
        FindAsync(f => f.FileType == fileType);

    public Task<List<SensorFileData>> GetFilesByPathAsync(string filePath) =>
        FindAsync(f => f.FilePath == filePath);

    public async Task<double> GetTotalStorageAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.SensorFiles.SumAsync(f => f.Size_KB);
    }

    public async Task<bool> UpdateFilePathAsync(int fileId, string newPath)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var file = await context.SensorFiles.FindAsync(fileId);
        if (file == null)
            return false;

        file.FilePath = newPath;
        await context.SaveChangesAsync();
        return true;
    }
}
