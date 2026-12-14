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

    /// <summary>Пользователя из токена больше нет.</summary>
    public const string Unauthenticated = "unauthenticated";

    /// <summary>Логин занят.</summary>
    public const string LoginTaken = "login_taken";

    /// <summary>Свободных мест нет; вместе с кодом выдаётся запасная парковка.</summary>
    public const string NoSpots = "no_spots";
}
