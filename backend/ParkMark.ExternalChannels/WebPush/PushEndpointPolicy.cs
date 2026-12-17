namespace ParkMark.ExternalChannels.WebPush;

internal static class PushEndpointPolicy
{
    private static readonly string[] BrowserHosts =
    [
        "fcm.googleapis.com",
        "updates.push.services.mozilla.com",
        "*.push.apple.com",
        "*.notify.windows.com"
    ];

    public static bool Allows(string? endpoint, string[] additionalHosts) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.HostNameType == UriHostNameType.Dns
        && uri.UserInfo.Length == 0
        && uri.Fragment.Length == 0
        && (BrowserHosts.Any(host => Matches(uri.IdnHost, host))
            || additionalHosts.Contains(uri.IdnHost, StringComparer.OrdinalIgnoreCase));

    private static bool Matches(string host, string pattern) =>
        pattern.StartsWith("*.", StringComparison.Ordinal)
            ? host.EndsWith(pattern[1..], StringComparison.OrdinalIgnoreCase)
            : host.Equals(pattern, StringComparison.OrdinalIgnoreCase);
}
