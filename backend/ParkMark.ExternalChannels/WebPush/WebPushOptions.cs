using System.Security.Cryptography;
using Lib.Net.Http.WebPush.Authentication;

namespace ParkMark.ExternalChannels.WebPush;

public sealed class WebPushOptions
{
    public const string SectionName = "Push";

    public string VapidSubject { get; set; } = "";
    public string VapidPublicKey { get; set; } = "";
    public string VapidPrivateKey { get; set; } = "";
    public string[] AllowedEndpointHosts { get; set; } = [];

    internal bool HasSenderCredentials =>
        !string.IsNullOrWhiteSpace(VapidSubject) && !string.IsNullOrWhiteSpace(VapidPrivateKey);

    internal bool CanSignPush()
    {
        if (!HasSenderCredentials || string.IsNullOrWhiteSpace(VapidPublicKey))
            return true;

        if (!Uri.TryCreate(VapidSubject, UriKind.Absolute, out var contact)
            || contact.Scheme is not ("mailto" or "https"))
            return false;

        try
        {
            using var authentication = new VapidAuthentication(VapidPublicKey, VapidPrivateKey) { Subject = VapidSubject };
            authentication.GetVapidSchemeAuthenticationHeaderValueParameter("https://fcm.googleapis.com");
            return true;
        }
        catch (Exception error) when (error is ArgumentException or FormatException or CryptographicException)
        {
            return false;
        }
    }
}
