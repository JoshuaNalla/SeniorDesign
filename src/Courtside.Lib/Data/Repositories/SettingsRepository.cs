using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class SettingsRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<SettingsData>(contextFactory)
{
    public async Task<SettingsData?> GetSettingsByPlayerAsync(int playerId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Players
            .Where(p => p.Player_ID == playerId)
            .Select(p => p.Settings)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    public Task<List<SettingsData>> GetByUnitSystemAsync(string unitSystem) =>
        FindAsync(s => s.UnitSystem == unitSystem);

    public Task<List<SettingsData>> GetByBeepStyleAsync(string beepStyle) =>
        FindAsync(s => s.BeepStyle == beepStyle);

    public async Task<bool> UpdateUnitSystemAsync(int settingsId, string unitSystem)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var settings = await context.UserSettings.FindAsync(settingsId);
        if (settings == null)
            return false;

        settings.UnitSystem = unitSystem;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateBeepStyleAsync(int settingsId, string beepStyle)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var settings = await context.UserSettings.FindAsync(settingsId);
        if (settings == null)
            return false;

        settings.BeepStyle = beepStyle;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> IsSettingsInUseAsync(int settingsId)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Players.AnyAsync(p => p.Settings_ID == settingsId);
    }
}
