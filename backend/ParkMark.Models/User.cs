using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;

namespace ParkMark.Models;

public class User
{
    private static readonly PasswordHasher<User> Hasher = new();

    private Guid Id { get; }

    private string EmployeeId { get; }

    private string Login { get; set; }

    private string PasswordHash { get; set; }

    private string FirstName { get; set; }

    private string LastName { get; set; }

    private string? MiddleName { get; set; }

    private UserRole Role { get; set; }

    private HashSet<UserTag> Tags { get; }

    private DateTimeOffset CreatedAt { get; }

    /// <summary>Предоставляет конструктор без параметров для материализации пользователя.</summary>
    private User() { }

    /// <summary>Создаёт пользователя, задаёт логин по ID сотрудника и сохраняет хеш пароля.</summary>
    public User(string employeeId,
        string password,
        string firstName,
        string lastName,
        UserRole role,
        IEnumerable<UserTag>? tags = null,
        string? middleName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(employeeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        Id = Guid.NewGuid();
        EmployeeId = employeeId;
        Login = EmployeeId;
        ChangePassword(password);
        FirstName = firstName;
        LastName = lastName;
        MiddleName = middleName;
        Role = role;
        Tags = tags is null ? new HashSet<UserTag>() : new HashSet<UserTag>(tags);
        CreatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Проверяет, есть ли у пользователя указанная метка.</summary>
    public bool HasTag(UserTag tag)
    {
        return Tags.Contains(tag);
    }
    
    /// <summary>Добавляет указанную метку пользователю.</summary>
    public void GrantTag(UserTag tag)
    {
        Tags.Add(tag);
    }
    /// <summary>Проверяет, совпадает ли роль пользователя с указанной ролью.</summary>
    public bool HasAccess(UserRole role) => Role == role;

    /// <summary>Удаляет указанную метку пользователя.</summary>
    public void RevokeTag(UserTag tag)
    {
        Tags.Remove(tag);
    }
    /// <summary>Меняет логин после проверки минимальной длины и наличия буквы и цифры.</summary>
    public void ChangeLogin(string login)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(login);
        if (login.Length >= 6 && login.Any(char.IsDigit) && login.Any(char.IsLetter))
            Login = login;
        else
            throw new ArgumentException("Логин должен содержать как минимум 6 символов, из которых 1 буква и 1 цифра");
    }

    /// <summary>Проверяет, что пароль не пуст, и сохраняет его новый хеш.</summary>
    [MemberNotNull(nameof(PasswordHash))]
    public void ChangePassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        PasswordHash = Hasher.HashPassword(this, password);
    }

    /// <summary>Проверяет введённый пароль по сохранённому хешу.</summary>
    public bool VerifyPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return false;

        return Hasher.VerifyHashedPassword(this, PasswordHash, password)
            != PasswordVerificationResult.Failed;
    }
}
