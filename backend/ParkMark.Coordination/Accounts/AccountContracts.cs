using ParkMark.Models;

namespace ParkMark.Coordination.Accounts;

/// <summary>Данные регистрации; логин по умолчанию равен ID сотрудника.</summary>
public sealed record RegisterCommand(
    string EmployeeId,
    string Password,
    string FirstName,
    string LastName,
    string? MiddleName);

/// <summary>Профиль пользователя.</summary>
public sealed record ProfileView(
    Guid Id,
    string EmployeeId,
    string Login,
    string FirstName,
    string LastName,
    string? MiddleName,
    UserRole Role,
    IReadOnlyList<UserTag> Tags);

/// <summary>Сотрудник в результатах поиска для «Назначить место».</summary>
/// <param name="FullName">«Фамилия Имя Отчество»; отчества может не быть.</param>
public sealed record UserSummaryView(
    Guid Id,
    string EmployeeId,
    string FullName,
    UserRole Role,
    IReadOnlyList<UserTag> Tags);

/// <summary>
/// Пользователь сеанса после ротации refresh-токена или смены пароля: для нового access-токена.
/// </summary>
/// <param name="Role">Роль, актуальная в БД на момент сценария.</param>
public sealed record SessionUserView(Guid UserId, UserRole Role);
