namespace ParkMark.Coordination;

/// <summary>Коды отказа сценариев. Входной слой переводит их в HTTP-ответы.</summary>
public static class CoordinationErrorCodes
{
    /// <summary>ID нет в списке сотрудников.</summary>
    public const string EmployeeNotFound = "employee_not_found";

    /// <summary>Сотрудник с этим ID уже зарегистрирован.</summary>
    public const string EmployeeAlreadyRegistered = "employee_already_registered";

    /// <summary>Неверный логин или пароль — один код на оба случая.</summary>
    public const string InvalidCredentials = "invalid_credentials";

    /// <summary>Refresh-токен неизвестен, отозван или его пользователя больше нет.</summary>
    public const string InvalidRefreshToken = "invalid_refresh_token";

    /// <summary>Текущий пароль, подтверждающий смену пароля или логина, неверен.</summary>
    public const string WrongCurrentPassword = "wrong_current_password";

    /// <summary>У пользователя действующая бронь или занятое место, поэтому свою метку сменить нельзя.</summary>
    public const string ActiveState = "active_state";

    /// <summary>Пользователя из токена больше нет.</summary>
    public const string Unauthenticated = "unauthenticated";

    /// <summary>Логин занят.</summary>
    public const string LoginTaken = "login_taken";

    /// <summary>Свободных мест нет; вместе с кодом выдаётся запасная парковка.</summary>
    public const string NoSpots = "no_spots";

    /// <summary>Брони нет или она чужая.</summary>
    public const string BookingNotFound = "booking_not_found";

    /// <summary>У сотрудника уже есть действующая бронь.</summary>
    public const string BookingAlreadyActive = "booking_already_active";

    /// <summary>Продление ещё не предложено: бронь не ждёт ответа на предложение продления.</summary>
    public const string ExtensionNotOffered = "extension_not_offered";

    /// <summary>Бронь уже продлевали; продление возможно один раз.</summary>
    public const string ExtensionAlreadyUsed = "extension_already_used";

    /// <summary>Бронь уже не ожидает прибытия: окончена, отменена или истекла, в том числе к моменту команды.</summary>
    public const string BookingNotActive = "booking_not_active";

    /// <summary>Сотрудник уже занимает место.</summary>
    public const string AlreadyOccupying = "already_occupying";

    /// <summary>Места нет на парковке.</summary>
    public const string SpotNotFound = "spot_not_found";

    /// <summary>Место занято, в том числе «под вопросом», или по другой причине не свободно.</summary>
    public const string SpotNotFree = "spot_not_free";

    /// <summary>Место закрыто администратором.</summary>
    public const string SpotUnavailable = "spot_unavailable";

    /// <summary>Место не подходит по меткам: например, место для людей с инвалидностью без метки инвалидности.</summary>
    public const string SpotNotAllowed = "spot_not_allowed";

    /// <summary>Место занято не этим пользователем или не занято вовсе.</summary>
    public const string NotYourSpot = "not_your_spot";

    /// <summary>Место не ждёт ответа на ночной вопрос: ответ устарел или вопроса не было.</summary>
    public const string NightCheckNotPending = "night_check_not_pending";

    /// <summary>Открытого вопроса администратора о занятии места нет: ответ устарел или вопроса не было.</summary>
    public const string MoveQuestionNotPending = "move_question_not_pending";

    /// <summary>Действие администратора ничего не меняет или недопустимо в текущем состоянии места.</summary>
    public const string TransitionNotAllowed = "transition_not_allowed";

    /// <summary>Пользователя, которому назначается место, нет.</summary>
    public const string UserNotFound = "user_not_found";

    /// <summary>Офлайн-конфликта нет.</summary>
    public const string ConflictNotFound = "conflict_not_found";

    /// <summary>Офлайн-конфликт уже разрешён администратором или автоматически.</summary>
    public const string ConflictAlreadyResolved = "conflict_already_resolved";

    /// <summary>Уведомления нет или оно чужое.</summary>
    public const string NotificationNotFound = "notification_not_found";

    /// <summary>Записи истории нет.</summary>
    public const string HistoryNotFound = "history_not_found";

    /// <summary>
    /// Входные данные не прошли проверку: формат логина, пустой пароль, размер страницы, курсор, чужой идентификатор
    /// клиентского события, пустая причина действия администратора.
    /// </summary>
    public const string ValidationFailed = "validation_failed";

    /// <summary>Операция требует роли, которой у пользователя нет.</summary>
    public const string Forbidden = "forbidden";
}
