namespace ParkMark.Input.Push;

/// <summary>Открытый ключ VAPID, который API отдаёт клиенту для создания подписки.</summary>
public sealed class PushOptions
{
    public string VapidPublicKey { get; set; } = "";
}
