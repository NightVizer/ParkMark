namespace ParkMark.Utility.Logging;

/// <summary>Уровень события технического журнала.</summary>
public enum LogSeverity
{
    /// <summary>Подробности для пошаговой отладки.</summary>
    Trace,

    /// <summary>Диагностические подробности.</summary>
    Debug,

    /// <summary>Обычный ход работы.</summary>
    Info,

    /// <summary>Нештатная ситуация, с которой операция справилась.</summary>
    Warning,

    /// <summary>Сбой операции.</summary>
    Error,

    /// <summary>Сбой, после которого приложение не может работать.</summary>
    Critical
}
