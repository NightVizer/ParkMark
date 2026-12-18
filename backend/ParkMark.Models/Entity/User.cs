using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;

namespace ParkMark.Models.Entity;

public class User
{
    private static readonly PasswordHasher<User> Hasher = new();

    public Guid Id { get; }

    public string EmployeeId { get; } = null!;

    public string Login { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    public string? MiddleName { get; private set; }

    public UserRole Role { get; private set; }

    private readonly List<UserTag> _tags = [];

    /// <summary>Предоставляет метки пользователя для чтения.</summary>
    public IReadOnlyCollection<UserTag> Tags => _tags.AsReadOnly();

    public DateTimeOffset CreatedAt { get; }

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
        if (tags is not null)
            _tags.AddRange(tags.Distinct());
        CreatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Проверяет, есть ли у пользователя указанная метка.</summary>
    public bool HasTag(UserTag tag)
    {
        return _tags.Contains(tag);
    }
    
    /// <summary>Добавляет указанную метку пользователю.</summary>
    public void GrantTag(UserTag tag)
    {
        if (!_tags.Contains(tag))
            _tags.Add(tag);
    }
    /// <summary>Проверяет, совпадает ли роль пользователя с указанной ролью.</summary>
    public bool HasAccess(UserRole role) => Role == role;

    /// <summary>Удаляет указанную метку пользователя.</summary>
    public void RevokeTag(UserTag tag)
    {
        _tags.Remove(tag);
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
