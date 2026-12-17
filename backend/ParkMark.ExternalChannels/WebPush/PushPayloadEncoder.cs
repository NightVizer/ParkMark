using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace ParkMark.ExternalChannels.WebPush
{
    internal class PushPayloadEncoder
    {
        private static readonly JsonSerializerOptions SerializerOptions =
            new(JsonSerializerDefaults.Web);

        internal static string Encode(WebPushMessage message)
            => JsonSerializer.Serialize(message, SerializerOptions);
    }
}
