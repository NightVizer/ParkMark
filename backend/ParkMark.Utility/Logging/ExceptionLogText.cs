using System.Text.RegularExpressions;

namespace ParkMark.Utility.Logging;

/// <summary>
/// Текст исключения для журнала: значения, похожие на секреты (пароль, токен), заменены на <c>***</c>, длина не больше
/// <see cref="MaxLength"/> символов, суррогатная пара на границе не разрезается. Стек не входит. Применяется
/// адаптером журнала к исключению любого события; полная политика данных журнала (разрешённые поля, маскирование
/// свойств) отложена (<c>deferred/05</c>).
/// </summary>
internal static partial class ExceptionLogText
{
    /// <summary>Предел длины текста в журнале.</summary>
    public const int MaxLength = 500;

    private const string Mask = "***";

    /// <summary>Замаскированный и обрезанный текст исключения.</summary>
    public static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var text = BearerPattern().Replace(exception.Message, "Bearer " + Mask);
        text = SecretPairPattern().Replace(text, match =>
        {
            var value = match.Groups["value"].Value;
            var quote = value[0] is '"' or '\'' ? value[0].ToString() : "";
            return match.Groups["key"].Value + match.Groups["sep"].Value + quote + Mask + quote;
        });
        text = JwtPattern().Replace(text, Mask);
        text = OpaqueTokenPattern().Replace(text, match => Guid.TryParse(match.Value, out _) ? match.Value : Mask);

        if (text.Length <= MaxLength)
            return text;

        var cut = MaxLength - 1;
        if (char.IsHighSurrogate(text[cut - 1]))
            cut--;
        return string.Concat(text.AsSpan(0, cut), "…");
    }

    /// <summary>Схема Bearer с токеном: <c>Bearer abc.def</c>.</summary>
    [GeneratedRegex(@"\bBearer\s+[\w\-.~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerPattern();

    /// <summary>
    /// Пара «ключ — значение», где ключ похож на секрет: <c>Password=x</c>, <c>token: x</c>, <c>"newPassword":"x"</c>,
    /// <c>'password': 'x'</c>. Значение — строка в кавычках (с экранированными кавычками внутри); без кавычек после
    /// <c>=</c> — всё до <c>;</c>, <c>&amp;</c> или конца строки, как в строке подключения и в адресе; без кавычек
    /// после <c>:</c> — слово до пробела или знака препинания.
    /// </summary>
    [GeneratedRegex(
        """(?<key>[\w-]*(?:password|passwd|pwd|пароль|token|secret|api[_-]?key)[\w-]*)(?<sep>['"]?\s*(?:(?<eq>=)|:)\s*)(?<value>"(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'|(?(eq)[^;&\r\n]+|[^\s;,&"'}\]]+))""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretPairPattern();

    /// <summary>JWT: три части base64url через точку, первая начинается с <c>eyJ</c>.</summary>
    [GeneratedRegex(@"\beyJ[\w-]*\.[\w-]+\.[\w-]*", RegexOptions.CultureInvariant)]
    private static partial Regex JwtPattern();

    /// <summary>
    /// Длинный непрозрачный токен без ключа рядом: 32 и больше символов base64url подряд, например refresh-токен.
    /// GUID под это правило тоже подходит, но сохраняется: он нужен для разбора и не секрет.
    /// </summary>
    [GeneratedRegex(@"(?<![\w-])[A-Za-z0-9_-]{32,}(?![\w-])", RegexOptions.CultureInvariant)]
    private static partial Regex OpaqueTokenPattern();
}
