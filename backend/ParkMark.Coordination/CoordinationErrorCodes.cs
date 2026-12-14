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

    /// <summary>Входные данные не прошли проверку: формат логина, пустой пароль, размер страницы, курсор.</summary>
    public const string ValidationFailed = "validation_failed";

    /// <summary>Операция требует роли, которой у пользователя нет.</summary>
    public const string Forbidden = "forbidden";
}
