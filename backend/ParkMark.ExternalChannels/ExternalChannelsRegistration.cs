using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.WebPush;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.ExternalChannels
{
    public static class ExternalChannelsRegistration
    {
        public static IServiceCollection AddExternalChannels(
            this IServiceCollection services)
        {
            services.AddHttpClient<IWebPushSender, WebPushSender>();

            return services;
        }
    }
}
