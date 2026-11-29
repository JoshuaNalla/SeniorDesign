
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class MotionCRUD : Repository<MotionData>
{
    // Get all motions belonging to a session
    public async Task<List<MotionData>> GetMotionsBySessionAsync(
        int sessionId)
    {
        return await FindAsync(m => m.Session_ID == sessionId);
    }

    // Get all motions belonging to a player
    public async Task<List<MotionData>> GetMotionsByPlayerAsync(
        int playerId)
    {
        return await FindAsync(
            m => m.Session.Player_ID == playerId);
    }

    // Get motions within an incoming ball speed range
    public async Task<List<MotionData>> GetByIncomingSpeedAsync(
        double minSpeed, double maxSpeed)
    {
        return await FindAsync(m =>
            m.IncomingBallSpeed_m_s >= minSpeed &&
            m.IncomingBallSpeed_m_s <= maxSpeed);
    }

    // Get motions within an outgoing ball speed range
    public async Task<List<MotionData>> GetByOutgoingSpeedAsync(
        double minSpeed, double maxSpeed)
    {
        return await FindAsync(m =>
            m.OutgoingBallSpeed_m_s >= minSpeed &&
            m.OutgoingBallSpeed_m_s <= maxSpeed);
    }

    // Get the average incoming ball speed for a session
    public async Task<double?> GetAverageIncomingSpeedAsync(
        int sessionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .AverageAsync(m => (double?)m.IncomingBallSpeed_m_s);
    }

    // Get the average outgoing ball speed for a session
    public async Task<double?> GetAverageOutgoingSpeedAsync(
        int sessionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .AverageAsync(m => (double?)m.OutgoingBallSpeed_m_s);
    }

    // Get the motion with the highest outgoing ball speed
    public async Task<MotionData?> GetFastestMotionAsync(
        int sessionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Motions
            .Where(m => m.Session_ID == sessionId)
            .OrderByDescending(m => m.OutgoingBallSpeed_m_s)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    // Get a motion including its session and player
    public async Task<MotionData?> GetMotionWithDetailsAsync(
        int motionId)
    {
        using var context = new SeniorDesignContext();

        return await context.Motions
            .Include(m => m.Session)
            .ThenInclude(s => s.Player)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Motion_ID == motionId);
    }
}
