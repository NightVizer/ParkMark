using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Ошибки ввода по полям в форме <c>ApiProblem.errors</c>: путь поля в JSON в camelCase → короткие сообщения. Сообщения
/// не содержат введённых значений: в поле может оказаться пароль или ФИО.
/// </summary>
internal sealed class ValidationErrors
{
    /// <summary>Обязательное поле не передано.</summary>
    public const string MissingField = "Обязательное поле не передано.";

    /// <summary>Значение не подходит по типу или формату, либо пустое там, где оно обязательно.</summary>
    public const string InvalidValue = "Неверное значение.";

    /// <summary>Тело запроса не читается как JSON нужной формы.</summary>
    public const string UnreadableBody = "Тело запроса не является корректным JSON.";

    /// <summary>Путь ошибки, относящейся ко всему телу запроса.</summary>
    public const string BodyPath = "$";

    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    /// <summary>Есть ли хоть одна ошибка.</summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>Добавляет сообщение к полю; повтор того же сообщения не дублируется.</summary>
    public void Add(string path, string message)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (!_errors.TryGetValue(path, out var messages))
            _errors[path] = messages = [];
        if (!messages.Contains(message, StringComparer.Ordinal))
            messages.Add(message);
    }

    /// <summary>Ошибки в форме <c>ApiProblem.errors</c>.</summary>
    public IReadOnlyDictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(error => error.Key, error => error.Value.ToArray(), StringComparer.Ordinal);

    /// <summary>
    /// Переводит ошибки привязки в ошибки по полям. Ключи привязки бывают путём JSON (<c>$.events[1].action</c>), путём
    /// свойства (<c>Events[1].Action</c>) или именем параметра; все они приводятся к пути JSON в camelCase. Тексты
    /// платформы заменяются своими: они называют внутренние типы. Поле, уже названное пропущенным, не дублируется.
    /// Ошибка всего тела остаётся, только если ни одно поле не названо: иначе она лишь следствие ошибки поля.
    /// </summary>
    public void AddModelState(ModelStateDictionary modelState, IReadOnlyCollection<string> bodyParameters)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentNullException.ThrowIfNull(bodyParameters);

        var bodyFailed = false;
        foreach (var (key, entry) in modelState)
        {
            if (entry.ValidationState != ModelValidationState.Invalid || entry.Errors.Count == 0)
                continue;

            var path = ToJsonPath(key, bodyParameters);
            if (path == BodyPath)
                bodyFailed = true;
            else if (!_errors.ContainsKey(path))
                Add(path, InvalidValue);
        }

        if (bodyFailed && !HasErrors)
            Add(BodyPath, UnreadableBody);
    }

    private static string ToJsonPath(string key, IReadOnlyCollection<string> bodyParameters)
    {
        var path = key;
        if (path.StartsWith(BodyPath, StringComparison.Ordinal))
            path = path[1..].TrimStart('.');

        foreach (var parameter in bodyParameters)
        {
            if (string.Equals(path, parameter, StringComparison.Ordinal))
                path = string.Empty;
            else if (path.StartsWith(parameter + ".", StringComparison.Ordinal))
                path = path[(parameter.Length + 1)..];
        }

        return path.Length == 0 ? BodyPath : CamelCase(path);
    }

    /// <summary>Приводит каждое имя в пути к camelCase так же, как сериализатор: <c>Events[1].Action</c> → <c>events[1].action</c>.</summary>
    private static string CamelCase(string path)
    {
        var result = new StringBuilder(path.Length);
        var name = new StringBuilder();
        foreach (var symbol in path)
        {
            if (symbol is '.' or '[' or ']')
            {
                result.Append(JsonNamingPolicy.CamelCase.ConvertName(name.ToString())).Append(symbol);
                name.Clear();
            }
            else
            {
                name.Append(symbol);
            }
        }

        return result.Append(JsonNamingPolicy.CamelCase.ConvertName(name.ToString())).ToString();
    }
}
