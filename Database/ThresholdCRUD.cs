
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class ThresholdCRUD : Repository<ThresholdData>
{
    // Get the threshold associated with a session
    public async Task<ThresholdData?> GetThresholdBySessionAsync(
        int sessionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Sessions
            .Where(s => s.Session_ID == sessionId)
            .Select(s => s.Threshold)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    // Get all sessions using a threshold
    public async Task<List<SessionData>> GetSessionsUsingThresholdAsync(
        int thresholdId)
    {
        using var context = new SeniorDesignContext();

        return await context.Sessions
            .Where(s => s.Threshold_ID == thresholdId)
            .AsNoTracking()
            .ToListAsync();
    }

    // Update position thresholds
    public async Task<bool> UpdatePositionCapsAsync(
        int thresholdId, double x, double y, double z)
    {
        using var context = new SeniorDesignContext();

        var threshold = await context.Thresholds.FindAsync(thresholdId);

        if (threshold == null)
            return false;

        threshold.XPositionCap = x;
        threshold.YPositionCap = y;
        threshold.ZPositionCap = z;

        await context.SaveChangesAsync();

        return true;
    }

    // Update velocity thresholds
    public async Task<bool> UpdateVelocityCapsAsync(
        int thresholdId, double x, double y, double z)
    {
        using var context = new SeniorDesignContext();

        var threshold = await context.Thresholds.FindAsync(thresholdId);

        if (threshold == null)
            return false;

        threshold.XVelocityCap = x;
        threshold.YVelocityCap = y;
        threshold.ZVelocityCap = z;

        await context.SaveChangesAsync();

        return true;
    }

    // Update acceleration thresholds
    public async Task<bool> UpdateAccelerationCapsAsync(
        int thresholdId, double x, double y, double z)
    {
        using var context = new SeniorDesignContext();

        var threshold = await context.Thresholds.FindAsync(thresholdId);

        if (threshold == null)
            return false;

        threshold.XAccelerationCap = x;
        threshold.YAccelerationCap = y;
        threshold.ZAccelerationCap = z;

        await context.SaveChangesAsync();

        return true;
    }

    // Check if a threshold is currently being used
    public async Task<bool> IsThresholdInUseAsync(int thresholdId)
    {
        using var context = new SeniorDesignContext();

        return await context.Sessions
            .AnyAsync(s => s.Threshold_ID == thresholdId);
    }
}
