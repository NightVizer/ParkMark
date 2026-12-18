using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ParkMark.DataAccess.Interfaces;
using System.Data.Common;

namespace ParkMark.DataAccess.Transactions;

public class UnitOfWork : IUnitOfWork
{
    private readonly ParkMarkDbContext _parkMarkDbContext;
    private IDbContextTransaction? _transaction;

    public UnitOfWork(ParkMarkDbContext parkMarkDbContext)
    {
        _parkMarkDbContext = parkMarkDbContext;
    }
    /// <inheritdoc />
    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is not null)
            throw new InvalidOperationException("Транзакция уже открыта");

        // Одна область DI может выполнить несколько транзакций подряд; отслеживание сбрасывается, чтобы чтения новой
        // транзакции видели текущее состояние БД, а не сущности, прочитанные раньше.
        _parkMarkDbContext.ChangeTracker.Clear();
        _parkMarkDbContext.SpotTagLinks.Reset();
        _transaction = await _parkMarkDbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CommitResult> CommitAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction ?? throw new InvalidOperationException("Сначала нужно вызвать BeginAsync");
        var committed = false;
        
        try
        {
            _parkMarkDbContext.SpotTagLinks.StageChanges();
            await _parkMarkDbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            committed = true;
            return CommitResult.Succeeded;
        }
        catch (DbUpdateException)
        {
            return CommitResult.Failed;
        }
        finally
        {
            _transaction = null;
            _parkMarkDbContext.SpotTagLinks.Reset();
            if (!committed)
                _parkMarkDbContext.ChangeTracker.Clear();
            await transaction.DisposeAsync();
        }
    }

    /// <inheritdoc />
    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction;
        if (transaction is null)
            return;
        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            _transaction = null;
            _parkMarkDbContext.ChangeTracker.Clear();
            _parkMarkDbContext.SpotTagLinks.Reset();
            await transaction.DisposeAsync();
        }
    }
}
