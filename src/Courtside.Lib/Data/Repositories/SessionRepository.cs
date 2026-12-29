using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class SessionRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<SessionData>(contextFactory)
{
    public Task<List<SessionData>> GetSessionsByPlayerAsync(int playerId) =>
        FindAsync(s => s.Player_ID == playerId);

    public Task<List<SessionData>> GetSessionsByThresholdAsync(int thresholdId) =>
        FindAsync(s => s.Threshold_ID == thresholdId);

    public Task<List<SessionData>> GetSessionsByTypeAsync(string type) =>
        FindAsync(s => s.Type == type);

    public Task<List<SessionData>> GetSessionsByDateRangeAsync(DateTime startDate, DateTime endDate) =>
        FindAsync(s => s.Date >= startDate && s.Date < endDate);

    public async Task<SessionData?> GetSessionWithDetailsAsync(int sessionId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Sessions
            .Include(s => s.Player)
            .Include(s => s.Threshold)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Session_ID == sessionId);
    }

    public async Task<double> GetTotalDurationByPlayerAsync(int playerId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Sessions
            .Where(s => s.Player_ID == playerId)
            .SumAsync(s => s.Duration_s);
    }
}
