using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Enities;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class UserRepository : IUserRepository
{
    private readonly ParkMarkDbContext _parkmarkDbContext;

    public UserRepository(ParkMarkDbContext parkMarkDbContext)
    {
        _parkmarkDbContext = parkMarkDbContext;
    }

    public async Task<User?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _parkmarkDbContext.Users.FirstOrDefaultAsync(x => x.Id == userId, ct);
        return await RefreshTagsAsync(user, ct);
    }

    public async Task<User?> GetByEmployeeIdAsync(string employeeId, CancellationToken ct = default)
    {
        var user = await _parkmarkDbContext.Users.FirstOrDefaultAsync(x => x.EmployeeId == employeeId, ct);
        return await RefreshTagsAsync(user, ct);
    }

    public async Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
    {
        var user = await _parkmarkDbContext.Users.FirstOrDefaultAsync(x => x.Login == login, ct);
        return await RefreshTagsAsync(user, ct);
    }

    public async Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default)
    {
        return await _parkmarkDbContext.Users.AnyAsync(x => x.Login == login, ct);
        
    }

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        if (_parkmarkDbContext.Users.Local.Any(x => x.Id == user.Id)
            || await _parkmarkDbContext.Users.AnyAsync(x => x.Id == user.Id, ct))
            throw new ArgumentException("Пользователь с таким id уже существует", nameof(user.Id));

        await _parkmarkDbContext.Users.AddAsync(user, ct);

        var tagLinks = user.Tags.Select(tag => new AppUserTag
        {
            UserId = user.Id,
            UserTagId = tag
        });
        _parkmarkDbContext.Set<AppUserTag>().AddRange(tagLinks);
    }

    /// <inheritdoc />
    public async Task GrantTagAsync(Guid userId, UserTag tag, CancellationToken ct = default)
    {
        Guid userTagId = LookupMapping.UserTagConverter.ConvertToProviderTyped(tag);

        await _parkmarkDbContext.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO app_user_tag (user_id, user_tag_id)
        VALUES ({userId}, {userTagId})
        ON CONFLICT (user_id, user_tag_id) DO NOTHING
        """,
        ct);
    }

    /// <inheritdoc />
    public async Task RevokeTagAsync(Guid userId, UserTag tag, CancellationToken ct = default)
    {
        await _parkmarkDbContext.Set<AppUserTag>()
            .Where(x => x.UserId == userId && x.UserTagId == tag)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<User?> RefreshTagsAsync(User? user, CancellationToken ct)
    {
        if (user is null)
            return null;

        var tagsFromDb = await _parkmarkDbContext.Set<AppUserTag>()
            .Where(x => x.UserId == user.Id)
            .Select(x => x.UserTagId)
            .ToListAsync(ct);

        foreach (var tag in user.Tags.Except(tagsFromDb).ToArray())
            user.RevokeTag(tag);

        foreach (var tag in tagsFromDb)
            user.GrantTag(tag);

        return user;
    }
}
