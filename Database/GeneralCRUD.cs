
using Microsoft.EntityFrameworkCore;
using SeniorDesign.ORM;
using System.Linq.Expressions;

namespace SeniorDesign.Database;

public class Repository<T> where T : class
{
    // CREATE
    public async Task<T> CreateAsync(T entity)
    {
        using var context = new SeniorDesignContext();

        await context.Set<T>().AddAsync(entity);
        await context.SaveChangesAsync();

        return entity;
    }

    // READ - Get all records
    public async Task<List<T>> GetAllAsync()
    {
        using var context = new SeniorDesignContext();

        return await context.Set<T>()
            .AsNoTracking()
            .ToListAsync();
    }

    // READ - Get a record by its primary key
    public async Task<T?> GetByIdAsync(int id)
    {
        using var context = new SeniorDesignContext();

        return await context.Set<T>().FindAsync(id);
    }

    // READ - Get records matching a condition
    public async Task<List<T>> FindAsync(
        Expression<Func<T, bool>> condition)
    {
        using var context = new SeniorDesignContext();

        return await context.Set<T>()
            .Where(condition)
            .AsNoTracking()
            .ToListAsync();
    }

    // UPDATE
    public async Task<bool> UpdateAsync(int id, T entity)
    {
        using var context = new SeniorDesignContext();

        var existingEntity = await context.Set<T>()
            .FindAsync(id);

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

    // DELETE
    public async Task<bool> DeleteAsync(int id)
    {
        using var context = new SeniorDesignContext();

        var entity = await context.Set<T>().FindAsync(id);

        if (entity == null)
            return false;

        context.Set<T>().Remove(entity);
        await context.SaveChangesAsync();

        return true;
    }

    // CHECK IF A RECORD EXISTS
    public async Task<bool> ExistsAsync(int id)
    {
        using var context = new SeniorDesignContext();

        return await context.Set<T>().FindAsync(id) != null;
    }

    // COUNT RECORDS
    public async Task<int> CountAsync()
    {
        using var context = new SeniorDesignContext();

        return await context.Set<T>().CountAsync();
    }
}

