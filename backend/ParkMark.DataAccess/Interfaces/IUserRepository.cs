using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IUserRepository
{
    /// <summary>Возвращает пользователя по идентификатору учётной записи или <see langword="null"/>, если он отсутствует.</summary>
    Task<User?> GetByIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Возвращает пользователя по табельному номеру сотрудника или <see langword="null"/>, если он ещё не зарегистрирован.</summary>
    Task<User?> GetByEmployeeIdAsync(string employeeId, CancellationToken ct = default);

    /// <summary>Возвращает пользователя по текущему логину или <see langword="null"/>, если логин не найден.</summary>
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);

    /// <summary>Проверяет, занят ли указанный логин.</summary>
    Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default);

    /// <summary>
    /// Ищет пользователей по ФИО и ID сотрудника без учёта регистра: каждое слово <paramref name="search"/>
    /// должно встретиться в фамилии, имени, отчестве или ID сотрудника. Пустая строка находит всех. Страница
    /// упорядочена по фамилии, имени и ID сотрудника; некорректный <paramref name="cursor"/> даёт
    /// <see cref="ArgumentException"/> с именем параметра <c>cursor</c>.
    /// </summary>
    Task<RepositoryPage<User>> SearchAsync(string search, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>Возвращает всех пользователей с ролью <paramref name="role"/>, упорядоченных по идентификатору.</summary>
    Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role, CancellationToken ct = default);

    /// <summary>Добавляет учётную запись пользователя для сохранения при фиксации транзакции.</summary>
    Task AddAsync(User user, CancellationToken ct = default);

    /// <summary>Выдаёт пользователю указанную метку. Повторная выдача безопасна.</summary>
    Task GrantTagAsync(Guid userId, UserTag tag, CancellationToken ct = default);

    /// <summary>Отзывает указанную метку у пользователя. Повторный отзыв безопасен.</summary>
    Task RevokeTagAsync(Guid userId, UserTag tag, CancellationToken ct = default);
}
