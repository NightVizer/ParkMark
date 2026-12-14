using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Enities;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class UserRepository : IUserRepository
{
    private const string LikeEscape = "\\";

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

    /// <inheritdoc />
    public async Task<RepositoryPage<User>> SearchAsync(
        string search, string? cursor, int limit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var query = _parkmarkDbContext.Users.AsQueryable();
        foreach (var word in search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var pattern = "%" + EscapeLikePattern(word) + "%";
            query = query.Where(x =>
                EF.Functions.ILike(x.LastName, pattern, LikeEscape)
                || EF.Functions.ILike(x.FirstName, pattern, LikeEscape)
                || (x.MiddleName != null && EF.Functions.ILike(x.MiddleName, pattern, LikeEscape))
                || EF.Functions.ILike(x.EmployeeId, pattern, LikeEscape));
        }

        if (cursor is not null)
        {
            var (lastName, firstName, employeeId) = ParseSearchCursor(cursor);
            query = query.Where(x => EF.Functions.GreaterThan(
                ValueTuple.Create(x.LastName, x.FirstName, x.EmployeeId),
                ValueTuple.Create(lastName, firstName, employeeId)));
        }

        var fetchCount = limit == int.MaxValue ? limit : limit + 1;
        var users = await query
            .OrderBy(x => x.LastName)
            .ThenBy(x => x.FirstName)
            .ThenBy(x => x.EmployeeId)
            .Take(fetchCount)
            .ToListAsync(ct);

        string? nextCursor = null;
        if (users.Count > limit)
        {
            users.RemoveAt(limit);
            nextCursor = FormatSearchCursor(users[^1]);
        }

        await RefreshTagsAsync(users, ct);
        return new RepositoryPage<User>(users, nextCursor);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role, CancellationToken ct = default)
    {
        var users = await _parkmarkDbContext.Users
            .Where(x => x.Role == role)
            .OrderBy(x => x.Id)
            .ToListAsync(ct);
        await RefreshTagsAsync(users, ct);
        return users;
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

        ApplyTags(user, tagsFromDb);
        return user;
    }

    /// <summary>Загружает метки сразу для всех пользователей страницы одним запросом.</summary>
    private async Task RefreshTagsAsync(IReadOnlyCollection<User> users, CancellationToken ct)
    {
        if (users.Count == 0)
            return;

        var userIds = users.Select(user => user.Id).ToArray();
        var tagLinks = await _parkmarkDbContext.Set<AppUserTag>()
            .Where(x => userIds.Contains(x.UserId))
            .Select(x => new { x.UserId, x.UserTagId })
            .ToListAsync(ct);
        var tagsByUser = tagLinks.ToLookup(x => x.UserId, x => x.UserTagId);

        foreach (var user in users)
            ApplyTags(user, tagsByUser[user.Id]);
    }

    private static void ApplyTags(User user, IEnumerable<UserTag> tagsFromDb)
    {
        var tags = tagsFromDb.ToArray();
        foreach (var tag in user.Tags.Except(tags).ToArray())
            user.RevokeTag(tag);

        foreach (var tag in tags)
            user.GrantTag(tag);
    }

    /// <summary>Экранирует символы шаблона LIKE, чтобы строка поиска искалась буквально.</summary>
    private static string EscapeLikePattern(string text) =>
        text.Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);

    /// <summary>Курсор — ключ сортировки последнего пользователя страницы: фамилия, имя, ID сотрудника.</summary>
    private static string FormatSearchCursor(User user) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(
            new[] { user.LastName, user.FirstName, user.EmployeeId }));

    private static (string LastName, string FirstName, string EmployeeId) ParseSearchCursor(string cursor)
    {
        try
        {
            var parts = JsonSerializer.Deserialize<string[]>(Convert.FromBase64String(cursor));
            if (parts is [{ } lastName, { } firstName, { } employeeId])
                return (lastName, firstName, employeeId);
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
        }

        throw new ArgumentException("Некорректный курсор поиска пользователей.", nameof(cursor));
    }
}
