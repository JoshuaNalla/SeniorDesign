using Microsoft.EntityFrameworkCore;
using SeniorDesign.Data.Entities;

namespace SeniorDesign.Data.Repositories;

public class PlayerRepository(IDbContextFactory<SeniorDesignContext> contextFactory)
    : Repository<PlayerData>(contextFactory)
{
    public Task<List<PlayerData>> GetPlayersByNameAsync(string name) =>
        FindAsync(player => player.Name.Contains(name));

    public Task<List<PlayerData>> GetPlayersByAgeAsync(int age) =>
        FindAsync(player => player.Age == age);
}
