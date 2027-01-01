using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class MotionRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<MotionData>(contextFactory)
{
    public Task<List<MotionData>> GetMotionsBySessionAsync(int sessionId) =>
        FindAsync(m => m.Session_ID == sessionId);

    public Task<List<MotionData>> GetMotionsByPlayerAsync(int playerId) =>
        FindAsync(m => m.Session.Player_ID == playerId);

    public Task<List<MotionData>> GetByIncomingSpeedAsync(double minSpeed, double maxSpeed) =>
        FindAsync(m => m.IncomingBallSpeed_m_s >= minSpeed && m.IncomingBallSpeed_m_s <= maxSpeed);

    public Task<List<MotionData>> GetByOutgoingSpeedAsync(double minSpeed, double maxSpeed) =>
        FindAsync(m => m.OutgoingBallSpeed_m_s >= minSpeed && m.OutgoingBallSpeed_m_s <= maxSpeed);

    public async Task<double?> GetAverageIncomingSpeedAsync(int sessionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .AverageAsync(m => (double?)m.IncomingBallSpeed_m_s);
    }

    public async Task<double?> GetAverageOutgoingSpeedAsync(int sessionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .AverageAsync(m => (double?)m.OutgoingBallSpeed_m_s);
    }

    public async Task<MotionData?> GetFastestMotionAsync(int sessionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .OrderByDescending(m => m.OutgoingBallSpeed_m_s)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    public async Task<MotionData?> GetMotionWithDetailsAsync(int motionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Motions
            .Include(m => m.Session)
            .ThenInclude(s => s.Player)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Motion_ID == motionId);
    }
}
