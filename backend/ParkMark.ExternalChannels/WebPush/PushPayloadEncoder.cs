using System.Text.Json;
using System.Text.Json.Serialization;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models;

namespace ParkMark.ExternalChannels.WebPush
{
    internal static class PushPayloadEncoder
    {
        private static readonly JsonSerializerOptions SerializerOptions =
            new(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter<NotificationType>(allowIntegerValues: false) }
            };

        internal static string Encode(PushMessage message)
            => JsonSerializer.Serialize(message, SerializerOptions);
    }
}
