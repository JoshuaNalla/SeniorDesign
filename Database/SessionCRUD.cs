
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class SessionCRUD : Repository<SessionData>
{
    // Get all sessions belonging to a player
    public async Task<List<SessionData>> GetSessionsByPlayerAsync(
        int playerId)
    {
        return await FindAsync(s => s.Player_ID == playerId);
    }

    // Get sessions using a specific threshold
    public async Task<List<SessionData>> GetSessionsByThresholdAsync(
        int thresholdId)
    {
        return await FindAsync(s => s.Threshold_ID == thresholdId);
    }

    // Get sessions by type
    public async Task<List<SessionData>> GetSessionsByTypeAsync(
        string type)
    {
        return await FindAsync(s => s.Type == type);
    }

    // Get sessions within a date range (end date exclusive)
    public async Task<List<SessionData>> GetSessionsByDateRangeAsync(
        DateTime startDate, DateTime endDate)
    {
        return await FindAsync(s =>
            s.Date >= startDate && s.Date < endDate);
    }

    // Get a session including its player and threshold
    public async Task<SessionData?> GetSessionWithDetailsAsync(
        int sessionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Sessions
            .Include(s => s.Player)
            .Include(s => s.Threshold)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Session_ID == sessionId);
    }

    // Get the total recorded duration for a player
    public async Task<double> GetTotalDurationByPlayerAsync(
        int playerId)
    {
        using var context = new SeniorDesignContext();

        return await context.Sessions
            .Where(s => s.Player_ID == playerId)
            .SumAsync(s => s.Duration_s);
    }
}
