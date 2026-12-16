using ParkMark.Coordination;

namespace ParkMark.Input.Api.Results;

/// <summary>HTTP-статус и заголовок ответа на русском для одного кода ошибки.</summary>
internal sealed record ApiErrorDescriptor(int Status, string Title);

/// <summary>
/// Единственное место, где выбирается HTTP-статус отказа: таблица «код → статус, заголовок». Новый код отказа
/// координации добавляется одной строкой.
/// </summary>
internal static class ApiErrorCatalog
{
    /// <summary>Структура запроса неверна.</summary>
    public const string ValidationFailed = CoordinationErrorCodes.ValidationFailed;

    /// <summary>Нет, неверный или истёкший access-токен.</summary>
    public const string Unauthenticated = CoordinationErrorCodes.Unauthenticated;

    /// <summary>Операция требует роли, которой нет.</summary>
    public const string Forbidden = CoordinationErrorCodes.Forbidden;

    /// <summary>Превышена частота запросов.</summary>
    public const string TooManyRequests = "too_many_requests";

    /// <summary>Непредвиденный сбой сервера.</summary>
    public const string InternalError = "internal_error";

    private static readonly IReadOnlyDictionary<string, ApiErrorDescriptor> Entries =
        new Dictionary<string, ApiErrorDescriptor>(StringComparer.Ordinal)
        {
            [ValidationFailed] = new(StatusCodes.Status400BadRequest, "Проверьте введённые данные"),
            [CoordinationErrorCodes.WrongCurrentPassword] = new(StatusCodes.Status400BadRequest, "Текущий пароль неверен"),

            [Unauthenticated] = new(StatusCodes.Status401Unauthorized, "Требуется вход"),
            [CoordinationErrorCodes.InvalidCredentials] = new(StatusCodes.Status401Unauthorized, "Неверный логин или пароль"),
            [CoordinationErrorCodes.InvalidRefreshToken] = new(StatusCodes.Status401Unauthorized, "Сеанс завершён, войдите снова"),

            [Forbidden] = new(StatusCodes.Status403Forbidden, "Недостаточно прав"),

            [CoordinationErrorCodes.EmployeeNotFound] = new(StatusCodes.Status404NotFound, "ID сотрудника не найден"),
            [CoordinationErrorCodes.BookingNotFound] = new(StatusCodes.Status404NotFound, "Бронь не найдена"),
            [CoordinationErrorCodes.SpotNotFound] = new(StatusCodes.Status404NotFound, "Место не найдено"),
            [CoordinationErrorCodes.UserNotFound] = new(StatusCodes.Status404NotFound, "Пользователь не найден"),
            [CoordinationErrorCodes.ConflictNotFound] = new(StatusCodes.Status404NotFound, "Конфликт не найден"),
            [CoordinationErrorCodes.NotificationNotFound] = new(StatusCodes.Status404NotFound, "Уведомление не найдено"),
            [CoordinationErrorCodes.HistoryNotFound] = new(StatusCodes.Status404NotFound, "Запись истории не найдена"),

            [CoordinationErrorCodes.EmployeeAlreadyRegistered] = new(StatusCodes.Status409Conflict, "Сотрудник уже зарегистрирован"),
            [CoordinationErrorCodes.LoginTaken] = new(StatusCodes.Status409Conflict, "Логин занят"),
            [CoordinationErrorCodes.ActiveState] = new(StatusCodes.Status409Conflict, "Метку нельзя менять при брони или занятом месте"),
            [CoordinationErrorCodes.NoSpots] = new(StatusCodes.Status409Conflict, "Мест нет"),
            [CoordinationErrorCodes.BookingAlreadyActive] = new(StatusCodes.Status409Conflict, "Бронь уже есть"),
            [CoordinationErrorCodes.AlreadyOccupying] = new(StatusCodes.Status409Conflict, "Вы уже занимаете место"),
            [CoordinationErrorCodes.ExtensionNotOffered] = new(StatusCodes.Status409Conflict, "Продление не предложено"),
            [CoordinationErrorCodes.ExtensionAlreadyUsed] = new(StatusCodes.Status409Conflict, "Бронь уже продлевали"),
            [CoordinationErrorCodes.BookingNotActive] = new(StatusCodes.Status409Conflict, "Бронь уже не действует"),
            [CoordinationErrorCodes.SpotNotFree] = new(StatusCodes.Status409Conflict, "Место не свободно"),
            [CoordinationErrorCodes.SpotUnavailable] = new(StatusCodes.Status409Conflict, "Место закрыто"),
            [CoordinationErrorCodes.SpotNotAllowed] = new(StatusCodes.Status409Conflict, "Место вам не подходит"),
            [CoordinationErrorCodes.NotYourSpot] = new(StatusCodes.Status409Conflict, "Это не ваше место"),
            [CoordinationErrorCodes.NightCheckNotPending] = new(StatusCodes.Status409Conflict, "Ночной вопрос уже не ждёт ответа"),
            [CoordinationErrorCodes.MoveQuestionNotPending] = new(StatusCodes.Status409Conflict, "Вопрос администратора уже не ждёт ответа"),
            [CoordinationErrorCodes.TransitionNotAllowed] = new(StatusCodes.Status409Conflict, "Действие недопустимо для места"),
            [CoordinationErrorCodes.ConflictAlreadyResolved] = new(StatusCodes.Status409Conflict, "Конфликт уже разрешён"),

            [TooManyRequests] = new(StatusCodes.Status429TooManyRequests, "Слишком много попыток, повторите позже"),

            [InternalError] = new(StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера")
        };

    /// <summary>Находит статус и заголовок кода; <see langword="false"/>, если кода нет в каталоге.</summary>
    public static bool TryGet(string code, out ApiErrorDescriptor descriptor) =>
        Entries.TryGetValue(code, out descriptor!);
}
