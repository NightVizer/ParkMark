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
}
