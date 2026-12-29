using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace SeniorDesign.Data.Repositories;

public class Repository<T>(IDbContextFactory<SeniorDesignContext> contextFactory) where T : class
{
    protected IDbContextFactory<SeniorDesignContext> ContextFactory { get; } = contextFactory;

    public async Task<T> CreateAsync(T entity)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        await context.Set<T>().AddAsync(entity);
        await context.SaveChangesAsync();

        return entity;
    }

    public async Task<List<T>> GetAllAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Set<T>()
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Set<T>().FindAsync(id);
    }

    public async Task<List<T>> FindAsync(Expression<Func<T, bool>> condition)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Set<T>()
            .Where(condition)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<bool> UpdateAsync(int id, T entity)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var existingEntity = await context.Set<T>().FindAsync(id);
        if (existingEntity == null)
            return false;

        var entry = context.Entry(existingEntity);
        foreach (var property in entry.Properties)
        {
            if (property.Metadata.IsPrimaryKey())
                continue;

            var clrProperty = property.Metadata.PropertyInfo;
            if (clrProperty == null)
                continue;

            property.CurrentValue = clrProperty.GetValue(entity);
        }

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        var entity = await context.Set<T>().FindAsync(id);
        if (entity == null)
            return false;

        context.Set<T>().Remove(entity);
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ExistsAsync(int id)
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Set<T>().FindAsync(id) != null;
    }

    public async Task<int> CountAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();

        return await context.Set<T>().CountAsync();
    }
}
