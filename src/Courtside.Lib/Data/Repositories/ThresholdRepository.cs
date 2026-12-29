using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class ThresholdRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<ThresholdData>(contextFactory)
{
    public async Task<ThresholdData?> GetThresholdBySessionAsync(int sessionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Sessions
            .Where(s => s.Session_ID == sessionId)
            .Select(s => s.Threshold)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    public async Task<List<SessionData>> GetSessionsUsingThresholdAsync(int thresholdId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Sessions
            .Where(s => s.Threshold_ID == thresholdId)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<bool> UpdatePositionCapsAsync(int thresholdId, double x, double y, double z)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var threshold = await context.Thresholds.FindAsync(thresholdId);
        if (threshold == null)
            return false;

        threshold.XPositionCap = x;
        threshold.YPositionCap = y;
        threshold.ZPositionCap = z;

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateVelocityCapsAsync(int thresholdId, double x, double y, double z)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var threshold = await context.Thresholds.FindAsync(thresholdId);
        if (threshold == null)
            return false;

        threshold.XVelocityCap = x;
        threshold.YVelocityCap = y;
        threshold.ZVelocityCap = z;

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateAccelerationCapsAsync(int thresholdId, double x, double y, double z)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var threshold = await context.Thresholds.FindAsync(thresholdId);
        if (threshold == null)
            return false;

        threshold.XAccelerationCap = x;
        threshold.YAccelerationCap = y;
        threshold.ZAccelerationCap = z;

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> IsThresholdInUseAsync(int thresholdId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Sessions.AnyAsync(s => s.Threshold_ID == thresholdId);
    }
}
