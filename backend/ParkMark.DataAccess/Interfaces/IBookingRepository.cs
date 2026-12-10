using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IBookingRepository
{
    /// <summary>Возвращает бронь по идентификатору в любом статусе или <see langword="null"/>, если бронь отсутствует.</summary>
    Task<Booking?> GetByIdAsync(Guid bookingId, CancellationToken cancellationToken = default);

    /// <summary>Находит предварительную бронь в статусе Active или ExtensionOffered.</summary>
    Task<Booking?> GetCurrentByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Добавляет новую бронь для сохранения при фиксации транзакции.</summary>
    Task AddAsync(Booking booking, CancellationToken cancellationToken = default);
}
