using ParkMark.DataAccess.Transactions;

namespace ParkMark.DataAccess.Interfaces;

public interface IUnitOfWork
{
    /// <summary>Начинает транзакцию для операций репозиториев.</summary>
    Task BeginAsync(CancellationToken cancellationToken = default);

    /// <summary>Сохраняет изменения и фиксирует транзакцию.</summary>
    Task<CommitResult> CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>Отменяет транзакцию.</summary>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
