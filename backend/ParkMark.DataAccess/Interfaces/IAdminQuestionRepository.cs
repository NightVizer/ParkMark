using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

/// <summary>
/// Вопросы администратора владельцам занятий. Закрывается вопрос методом модели <see cref="AdminQuestion.Close"/>:
/// в транзакции изменение сохраняется при фиксации. Открытый вопрос у места один: второй отклоняет UNIQUE при фиксации.
/// </summary>
public interface IAdminQuestionRepository
{
    /// <summary>Добавляет вопрос для сохранения при фиксации транзакции.</summary>
    Task AddAsync(AdminQuestion question, CancellationToken ct = default);

    /// <summary>Возвращает вопрос по идентификатору, открытый или закрытый, или <see langword="null"/>.</summary>
    Task<AdminQuestion?> GetByIdAsync(Guid questionId, CancellationToken ct = default);

    /// <summary>Возвращает открытый вопрос о месте или <see langword="null"/>, если открытого вопроса нет.</summary>
    Task<AdminQuestion?> GetOpenBySpotIdAsync(Guid spotId, CancellationToken ct = default);
}
