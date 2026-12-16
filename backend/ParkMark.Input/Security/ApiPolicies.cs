namespace ParkMark.Input.Security;

/// <summary>Имена политик авторизации входного слоя.</summary>
internal static class ApiPolicies
{
    /// <summary>
    /// Административные операции: в access-токене роль <c>Admin</c>. Политика в БД не обращается — роль по БД сверяет
    /// координация и отвечает разжалованному администратору <c>forbidden</c>.
    /// </summary>
    public const string Admin = "Admin";
}
