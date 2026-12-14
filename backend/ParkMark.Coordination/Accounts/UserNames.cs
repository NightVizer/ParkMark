using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Accounts;

/// <summary>Как имя пользователя показывается в ответах.</summary>
internal static class UserNames
{
    /// <summary>«Фамилия Имя Отчество»; без отчества — «Фамилия Имя».</summary>
    public static string FullName(User user) =>
        string.Join(' ', new[] { user.LastName, user.FirstName, user.MiddleName }.Where(p => !string.IsNullOrWhiteSpace(p)));
}
