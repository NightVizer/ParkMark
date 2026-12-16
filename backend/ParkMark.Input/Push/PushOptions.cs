namespace ParkMark.Input.Push;

/// <summary>
/// Настройки push (секция <c>Push</c>): открытый ключ VAPID, который клиент получает для подписки устройства.
/// Публичный, потому что его получает контроллер push-подписок.
/// </summary>
public sealed class PushOptions
{
    /// <summary>Имя секции настроек.</summary>
    public const string SectionName = "Push";

    /// <summary>Открытый ключ VAPID; непустой, проверяется при старте.</summary>
    public string VapidPublicKey { get; set; } = "";
}
