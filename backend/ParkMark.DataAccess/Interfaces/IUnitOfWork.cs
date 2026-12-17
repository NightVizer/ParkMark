using ParkMark.DataAccess.Transactions;

namespace ParkMark.DataAccess.Interfaces;

public interface IUnitOfWork
{
    /// <summary>
    /// Начинает транзакцию для операций репозиториев и сбрасывает отслеживание: чтения транзакции видят текущее
    /// состояние БД, а не сущности, прочитанные прежними транзакциями той же области.
    /// </summary>
    Task BeginAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Сохраняет изменения и фиксирует транзакцию. Метки отслеживаемых мест сохраняются вместе с ними: связи
    /// <c>parking_spot_tag</c> приводятся к меткам модели места.
    /// </summary>
    Task<CommitResult> CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>Отменяет транзакцию.</summary>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
