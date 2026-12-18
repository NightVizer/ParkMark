using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace ParkMark.ExternalChannels.WebPush;

public static class PushSubscriptionKeys
{
    public static bool IsValidPublicKey(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        try
        {
            var bytes = WebEncoders.Base64UrlDecode(value);
            if (bytes.Length != 65 || bytes[0] != 4)
                return false;

            using var key = ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = bytes[1..33], Y = bytes[33..] }
            });
            return true;
        }
        catch (Exception error) when (error is FormatException or ArgumentException or CryptographicException)
        {
            return false;
        }
    }

    public static bool IsValidAuthSecret(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        try
        {
            return WebEncoders.Base64UrlDecode(value).Length == 16;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
