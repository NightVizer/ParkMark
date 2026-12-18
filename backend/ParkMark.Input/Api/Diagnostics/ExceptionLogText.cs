using System.Text.RegularExpressions;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Текст исключения для журнала: значения, похожие на секреты (пароль, токен), заменены на <c>***</c>, длина не больше
/// <see cref="MaxLength"/> символов. Стек не входит. Это узкое правило для <c>api.unhandled</c>; полная политика данных
/// журнала отложена (<c>deferred/05</c>).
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
            var quote = value.Length > 1 && value[0] is '"' or '\'' ? value[0].ToString() : "";
            return match.Groups["key"].Value + match.Groups["sep"].Value + quote + Mask + quote;
        });
        text = JwtPattern().Replace(text, Mask);

        return text.Length <= MaxLength ? text : string.Concat(text.AsSpan(0, MaxLength - 1), "…");
    }

    /// <summary>Схема Bearer с токеном: <c>Bearer abc.def</c>.</summary>
    [GeneratedRegex(@"\bBearer\s+[\w\-.~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerPattern();

    /// <summary>
    /// Пара «ключ — значение», где ключ похож на секрет: <c>Password=x</c>, <c>token: x</c>, <c>"newPassword":"x"</c>.
    /// Значение — строка в кавычках или слово до пробела, <c>;</c>, <c>,</c>, <c>&amp;</c> или скобки.
    /// </summary>
    [GeneratedRegex(
        """(?<key>[\w-]*(?:password|passwd|pwd|пароль|token|secret|api[_-]?key)[\w-]*)(?<sep>"?\s*[:=]\s*)(?<value>"[^"]*"|'[^']*'|[^\s;,&"'}\]]+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretPairPattern();

    /// <summary>JWT: три части base64url через точку, первая начинается с <c>eyJ</c>.</summary>
    [GeneratedRegex(@"\beyJ[\w-]*\.[\w-]+\.[\w-]*", RegexOptions.CultureInvariant)]
    private static partial Regex JwtPattern();
}
