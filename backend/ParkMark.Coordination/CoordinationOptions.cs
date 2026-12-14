namespace ParkMark.Coordination;

/// <summary>Настройки координации из секции «Coordination».</summary>
internal sealed class CoordinationOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Coordination";

    /// <summary>Парковка MVP.</summary>
    public Guid ParkingId { get; set; }

    /// <summary>Сколько раз сценарий выполняется заново, если фиксацию отклонила БД (конфликт записи).</summary>
    public int CommitAttempts { get; set; } = 3;
}
