using ParkMark.Models;

namespace ParkMark.Coordination.Accounts;

/// <summary>Сотрудник из списка допустимых ID: с какой ролью он регистрируется.</summary>
internal sealed record EmployeeRecord(string EmployeeId, UserRole Role);

/// <summary>Список сотрудников, которым разрешена регистрация.</summary>
internal interface IEmployeeDirectory
{
    /// <summary>Возвращает сотрудника по ID или <see langword="null"/>, если ID нет в списке.</summary>
    EmployeeRecord? Find(string employeeId);
}

/// <summary>Список сотрудников, заданный в коде (решение 18.11.2026). Другого способа получить администратора нет.</summary>
internal sealed class InCodeEmployeeDirectory : IEmployeeDirectory
{
    private static readonly IReadOnlyDictionary<string, EmployeeRecord> Employees =
        Enumerable.Range(1, 50).Select(n => new EmployeeRecord($"EMP{n:000}", UserRole.Employee))
            .Concat(Enumerable.Range(1, 3).Select(n => new EmployeeRecord($"ADM{n:000}", UserRole.Admin)))
            .ToDictionary(e => e.EmployeeId, StringComparer.Ordinal);

    /// <inheritdoc />
    public EmployeeRecord? Find(string employeeId) =>
        employeeId is not null && Employees.TryGetValue(employeeId, out var employee) ? employee : null;
}
