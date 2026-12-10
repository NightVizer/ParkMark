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

    /// <summary>Добавляет учётную запись пользователя для сохранения при фиксации транзакции.</summary>
    Task AddAsync(User user, CancellationToken ct = default);

    /// <summary>Выдаёт пользователю указанную метку. Повторная выдача безопасна.</summary>
    Task GrantTagAsync(Guid userId, UserTag tag, CancellationToken ct = default);

    /// <summary>Отзывает указанную метку у пользователя. Повторный отзыв безопасен.</summary>
    Task RevokeTagAsync(Guid userId, UserTag tag, CancellationToken ct = default);
}
