using System.Net;
using ParkMark.ExternalChannels.Push;

namespace ParkMark.ExternalChannels.WebPush
{
    internal static class PushResponseClassifier
    {
        internal static PushDeliveryResult Classify(HttpStatusCode statusCode)
        {
            if (statusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                return PushDeliveryResult.SubscriptionInvalid;

            return (int)statusCode is >= 200 and < 300
                ? PushDeliveryResult.Delivered
                : PushDeliveryResult.Failed;
        }
    }
}
