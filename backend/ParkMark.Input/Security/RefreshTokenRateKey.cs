using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ParkMark.Input.Security;

/// <summary>
/// Помечает операцию, у которой ограничение частоты считается по refresh-токену из тела, а не по IP: обмен токена.
/// За общим внешним IP офиса фоновые обмены сотен клиентов иначе исчерпали бы общий лимит. Подобрать токен нельзя
/// (32 случайных байта), а поток случайных токенов с одного адреса сдерживает общий предел адреса
/// (<c>RateLimiting:RefreshAddressPermitLimit</c>). Ставится вместе с <c>[EnableRateLimiting(AuthRateLimit.Policy)]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RateLimitByRefreshTokenAttribute : Attribute;

/// <summary>
/// Ключ лимита по refresh-токену. Ограничение частоты выбирает счётчик синхронно и тела не читает, поэтому
/// <see cref="RefreshTokenRateKeyMiddleware"/> заранее читает начало тела помеченной операции и кладёт хеш токена в
/// запрос; тело затем перематывается для привязки модели.
/// </summary>
internal static class RefreshTokenRateKey
{
    /// <summary>Сколько байт тела читается в поисках токена. Тело длиннее — лимит по IP, как у прочих операций.</summary>
    public const int MaxBodyBytes = 4096;

    private static readonly object ItemKey = new();

    /// <summary>Хеш refresh-токена запроса или <see langword="null"/>, если его не удалось прочитать.</summary>
    public static string? Get(HttpContext http) => http.Items.TryGetValue(ItemKey, out var value) ? value as string : null;

    /// <summary>Запоминает хеш токена; сам токен в запросе не хранится.</summary>
    public static void Set(HttpContext http, string refreshToken) =>
        http.Items[ItemKey] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}

/// <summary>Читает refresh-токен из тела операций с <see cref="RateLimitByRefreshTokenAttribute"/> до ограничения частоты.</summary>
internal sealed class RefreshTokenRateKeyMiddleware(RequestDelegate next)
{
    /// <summary>Обрабатывает запрос.</summary>
    public async Task InvokeAsync(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<RateLimitByRefreshTokenAttribute>() is not null
            && await ReadTokenAsync(http) is { } refreshToken)
        {
            RefreshTokenRateKey.Set(http, refreshToken);
        }

        await next(http);
    }

    private static async Task<string?> ReadTokenAsync(HttpContext http)
    {
        var request = http.Request;
        request.EnableBuffering();
        var buffer = new byte[RefreshTokenRateKey.MaxBodyBytes + 1];
        var length = 0;
        try
        {
            int read;
            while (length < buffer.Length
                   && (read = await request.Body.ReadAsync(buffer.AsMemory(length), http.RequestAborted)) > 0)
            {
                length += read;
            }
        }
        catch (BadHttpRequestException)
        {
            // Испорченное тело: лимит по IP, а ответ даст привязка модели, как без этого шага.
            return null;
        }
        finally
        {
            request.Body.Position = 0;
        }

        return length > RefreshTokenRateKey.MaxBodyBytes ? null : FindToken(buffer.AsSpan(0, length));
    }

    /// <summary>
    /// Строка «refreshToken» верхнего уровня JSON-объекта; имя без учёта регистра, при повторе поля — последнее
    /// значение, как при привязке модели.
    /// </summary>
    private static string? FindToken(ReadOnlySpan<byte> json)
    {
        string? token = null;
        try
        {
            var reader = new Utf8JsonReader(json);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return null;

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isToken = string.Equals(reader.GetString(), "refreshToken", StringComparison.OrdinalIgnoreCase);
                if (!reader.Read())
                    return null;
                if (isToken)
                    token = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                reader.Skip();
            }
        }
        catch (JsonException)
        {
            // Тело не JSON — привязка модели ответит сама, лимит считается по IP.
            return null;
        }

        return token;
    }
}
