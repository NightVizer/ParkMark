using System.Diagnostics.CodeAnalysis;
using ParkMark.Coordination;

namespace ParkMark.Input.Api.Results;

/// <summary>HTTP-статус и заголовок ответа на русском для одного кода ошибки.</summary>
internal sealed record ApiErrorDescriptor(int Status, string Title);

/// <summary>
/// Единственное место, где выбирается HTTP-статус отказа: таблица «код → статус, заголовок». Новый код отказа
/// координации добавляется одной строкой. <c>404</c> — только объект, ID которого стоит в пути запроса, и неизвестный
/// маршрут. Коды «не найдено» для объектов не из пути (ID из тела, автор конфликта) — <c>400</c>: статус выбирается по
/// коду, поэтому такой код не должен означать объект из пути ни в одной операции. Коды, общие с координацией (<c>validation_failed</c>,
/// <c>unauthenticated</c>, <c>forbidden</c>), входной слой берёт из <see cref="CoordinationErrorCodes"/>.
/// </summary>
internal static class ApiErrorCatalog
{
    /// <summary>Пути нет среди операций API.</summary>
    public const string RouteNotFound = "route_not_found";

    /// <summary>Путь есть, но с другим HTTP-методом.</summary>
    public const string MethodNotAllowed = "method_not_allowed";

    /// <summary>Превышена частота запросов.</summary>
    public const string TooManyRequests = "too_many_requests";

    /// <summary>Непредвиденный сбой сервера.</summary>
    public const string InternalError = "internal_error";

    private static readonly IReadOnlyDictionary<string, ApiErrorDescriptor> Entries =
        new Dictionary<string, ApiErrorDescriptor>(StringComparer.Ordinal)
        {
            [CoordinationErrorCodes.ValidationFailed] = new(StatusCodes.Status400BadRequest, "Проверьте введённые данные"),
            [CoordinationErrorCodes.WrongCurrentPassword] = new(StatusCodes.Status400BadRequest, "Текущий пароль неверен"),
            [CoordinationErrorCodes.EmployeeNotFound] = new(StatusCodes.Status400BadRequest, "ID сотрудника не найден"),
            [CoordinationErrorCodes.UserNotFound] = new(StatusCodes.Status400BadRequest, "Пользователь не найден"),

            [CoordinationErrorCodes.Unauthenticated] = new(StatusCodes.Status401Unauthorized, "Требуется вход"),
            [CoordinationErrorCodes.InvalidCredentials] = new(StatusCodes.Status401Unauthorized, "Неверный логин или пароль"),
            [CoordinationErrorCodes.InvalidRefreshToken] = new(StatusCodes.Status401Unauthorized, "Сеанс завершён, войдите снова"),

            [CoordinationErrorCodes.Forbidden] = new(StatusCodes.Status403Forbidden, "Недостаточно прав"),

            [RouteNotFound] = new(StatusCodes.Status404NotFound, "Адрес не найден"),
            [CoordinationErrorCodes.BookingNotFound] = new(StatusCodes.Status404NotFound, "Бронь не найдена"),
            [CoordinationErrorCodes.SpotNotFound] = new(StatusCodes.Status404NotFound, "Место не найдено"),
            [CoordinationErrorCodes.ConflictNotFound] = new(StatusCodes.Status404NotFound, "Конфликт не найден"),
            [CoordinationErrorCodes.NotificationNotFound] = new(StatusCodes.Status404NotFound, "Уведомление не найдено"),
            [CoordinationErrorCodes.HistoryNotFound] = new(StatusCodes.Status404NotFound, "Запись истории не найдена"),

            [MethodNotAllowed] = new(StatusCodes.Status405MethodNotAllowed, "Метод не поддерживается"),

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
    public static bool TryGet(string code, [MaybeNullWhen(false)] out ApiErrorDescriptor descriptor) =>
        Entries.TryGetValue(code, out descriptor);
}
