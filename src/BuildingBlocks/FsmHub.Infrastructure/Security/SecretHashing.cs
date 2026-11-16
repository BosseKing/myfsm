using System.Security.Cryptography;
using System.Text;

namespace FsmHub.Infrastructure.Security;

public static class SecretHashing
{
    /// <summary>SHA-256 en hexadécimal minuscule (pour secrets à forte entropie : refresh tokens, clés d'API).</summary>
    public static string Sha256Hex(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Comparaison à temps constant de deux chaînes hexadécimales.</summary>
    public static bool FixedTimeEqualsHex(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(a.ToLowerInvariant()),
            Encoding.ASCII.GetBytes(b.ToLowerInvariant()));

    /// <summary>Secret aléatoire URL-safe (base64url) de <paramref name="bytes"/> octets.</summary>
    public static string RandomUrlSafeToken(int bytes = 32) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
