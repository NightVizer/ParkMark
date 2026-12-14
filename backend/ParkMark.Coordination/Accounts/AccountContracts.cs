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
