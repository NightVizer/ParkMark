using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace ParkMark.ExternalChannels.WebPush
{
    internal static class PushResponseClassifier
    {
        internal static WebPushSendOutcome Classify(HttpStatusCode statusCode)
        {
            if (statusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                return WebPushSendOutcome.InvalidSubscription;

            return (int)statusCode is >= 200 and < 300
                ? WebPushSendOutcome.Accepted
                : WebPushSendOutcome.Failed;
        }
    }
}
