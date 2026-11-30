
using Microsoft.EntityFrameworkCore;
using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class SettingsCRUD : Repository<SettingsData>
{
    // Get the settings associated with a player
    public async Task<SettingsData?> GetSettingsByPlayerAsync(
        int playerId)
    {
        using var context = new SeniorDesignContext();

        return await context.Players
            .Where(p => p.Player_ID == playerId)
            .Select(p => p.Settings)
            .AsNoTracking()
            .FirstOrDefaultAsync();
    }

    // Get settings using a specific unit system
    public async Task<List<SettingsData>> GetByUnitSystemAsync(
        string unitSystem)
    {
        return await FindAsync(s => s.UnitSystem == unitSystem);
    }

    // Get settings using a specific beep style
    public async Task<List<SettingsData>> GetByBeepStyleAsync(
        string beepStyle)
    {
        return await FindAsync(s => s.BeepStyle == beepStyle);
    }

    // Update the unit system
    public async Task<bool> UpdateUnitSystemAsync(
        int settingsId, string unitSystem)
    {
        using var context = new SeniorDesignContext();

        var settings = await context.UserSettings.FindAsync(settingsId);

        if (settings == null)
            return false;

        settings.UnitSystem = unitSystem;

        await context.SaveChangesAsync();

        return true;
    }

    // Update the beep style
    public async Task<bool> UpdateBeepStyleAsync(
        int settingsId, string beepStyle)
    {
        using var context = new SeniorDesignContext();

        var settings = await context.UserSettings.FindAsync(settingsId);

        if (settings == null)
            return false;

        settings.BeepStyle = beepStyle;

        await context.SaveChangesAsync();

        return true;
    }

    // Check if settings are currently being used
    public async Task<bool> IsSettingsInUseAsync(int settingsId)
    {
        using var context = new SeniorDesignContext();

        return await context.Players
            .AnyAsync(p => p.Settings_ID == settingsId);
    }
}
