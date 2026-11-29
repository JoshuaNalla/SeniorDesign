using SeniorDesign.Database;
using SeniorDesign.ORM;

namespace SeniorDesign.Database;

public class PlayerCRUD : Repository<PlayerData>
{
    public async Task<List<PlayerData>> GetPlayersByNameAsync(
        string name)
    {
        return await FindAsync(
            player => player.Name.Contains(name)
        );
    }

    public async Task<List<PlayerData>> GetPlayersByAgeAsync(
        int age)
    {
        return await FindAsync(
            player => player.Age == age
        );
    }
}