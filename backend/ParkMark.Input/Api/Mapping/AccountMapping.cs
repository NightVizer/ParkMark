using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>Учётная запись: запросы → команды координации, представления → DTO.</summary>
internal static class AccountMapping
{
    /// <summary>Запрос регистрации → команда регистрации.</summary>
    public static RegisterCommand ToCommand(RegisterRequest request) =>
        new(request.EmployeeId, request.Password, request.FirstName, request.LastName, request.MiddleName);

    /// <summary>Профиль → ответ с ролью и метками контракта.</summary>
    public static ProfileResponse ToResponse(ProfileView profile) => new()
    {
        Id = profile.Id,
        EmployeeId = profile.EmployeeId,
        Login = profile.Login,
        FirstName = profile.FirstName,
        LastName = profile.LastName,
        MiddleName = profile.MiddleName,
        Role = ContractEnums.ToContract(profile.Role),
        Tags = profile.Tags.Select(ContractEnums.ToContract).ToArray()
    };

    /// <summary>Сотрудник из поиска → краткие сведения с ролью и метками контракта.</summary>
    public static UserSummaryResponse ToResponse(UserSummaryView user) => new()
    {
        Id = user.Id,
        EmployeeId = user.EmployeeId,
        FullName = user.FullName,
        Role = ContractEnums.ToContract(user.Role),
        Tags = user.Tags.Select(ContractEnums.ToContract).ToArray()
    };

    /// <summary>Страница сотрудников из поиска → страница контракта.</summary>
    public static Page<UserSummaryResponse> ToResponse(PageView<UserSummaryView> page) => new()
    {
        Items = page.Items.Select(ToResponse).ToArray(),
        NextCursor = page.NextCursor
    };
}
