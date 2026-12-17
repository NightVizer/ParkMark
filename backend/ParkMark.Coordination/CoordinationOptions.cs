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

    /// <summary>Размер страницы списка, если клиент его не задал.</summary>
    public int DefaultPageLimit { get; set; } = 20;

    /// <summary>Наибольший размер страницы списка: больший запрос урезается до него.</summary>
    public int MaxPageLimit { get; set; } = 100;

    /// <summary>Интервал отчёта о загрузке в минутах, если администратор его не задал.</summary>
    public int DefaultBucketMinutes { get; set; } = 60;

    /// <summary>Сколько наступивших заданий «Запуск по времени» обрабатывает за один вызов.</summary>
    public int DueBatchSize { get; set; } = 100;

    /// <summary>
    /// Окно терпимости к повтору refresh-токена: повтор токена, заменённого не раньше этого срока назад (оборванный
    /// ответ, две вкладки), отклоняется без отзыва остальных сеансов. Повтор позже окна — признак кражи.
    /// </summary>
    public TimeSpan RefreshTokenReuseGrace { get; set; } = TimeSpan.FromSeconds(30);
}
