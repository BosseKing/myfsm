using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Notifications.Infrastructure;

/// <summary>Clés VAPID (variables VAPID_* du .env). Sans clés : push désactivé, la cloche fonctionne.</summary>
public sealed class PushOptions
{
    public const string Section = "Push";

    /// <summary>Clé publique (point P-256 non compressé, base64url, 65 octets).</summary>
    public string? VapidPublicKey { get; set; }

    /// <summary>Clé privée (scalaire P-256, base64url, 32 octets). Secret : jamais dans le dépôt.</summary>
    public string? VapidPrivateKey { get; set; }

    /// <summary>Contact pour les services push (« mailto:… » ou « https://… »).</summary>
    public string VapidSubject { get; set; } = "mailto:contact@example.com";
}

/// <summary>
/// Web Push sans bibliothèque tierce (la bibliothèque WebPush dépend d'une version vulnérable de BouncyCastle) :
/// chiffrement « aes128gcm » (RFC 8291 : ECDH P-256, HKDF-SHA256, AES-128-GCM) et authentification VAPID
/// (RFC 8292 : jeton JWT ES256), avec la cryptographie intégrée à .NET.
/// </summary>
internal sealed partial class WebPushSender(IHttpClientFactory http, IOptions<PushOptions> options, TimeProvider clock, ILogger<WebPushSender> logger) : IPushSender
{
    public const string HttpClientName = "webpush";
    private const int RecordSize = 4096;

    public bool Available => !string.IsNullOrWhiteSpace(options.Value.VapidPublicKey) && !string.IsNullOrWhiteSpace(options.Value.VapidPrivateKey);

    public string? PublicKey => Available ? options.Value.VapidPublicKey : null;

    public async Task<PushOutcome> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { title = message.Title, body = message.Body, url = message.Url, tag = message.Tag },
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var body = Encrypt(payload, Base64Url(subscription.P256dh), Base64Url(subscription.Auth));
            var endpoint = new Uri(subscription.Endpoint);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Content.Headers.ContentEncoding.Add("aes128gcm");
            request.Headers.TryAddWithoutValidation("TTL", "86400");
            request.Headers.TryAddWithoutValidation("Urgency", "normal");
            request.Headers.TryAddWithoutValidation("Authorization", AuthorizationHeader(endpoint.GetLeftPart(UriPartial.Authority)));
            using var response = await http.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return PushOutcome.Sent;
            }

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return PushOutcome.Gone;
            }

            LogRejected((int)response.StatusCode);
            return PushOutcome.Failed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or CryptographicException or FormatException)
        {
            LogFailed(ex);
            return PushOutcome.Failed;
        }
    }

    /// <summary>Corps « aes128gcm » : en-tête (sel, taille d'enregistrement, clé publique éphémère) puis contenu chiffré.</summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] userPublicKey, byte[] authSecret)
    {
        using var ephemeral = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, userPublicKey, authSecret, ephemeral, RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>Même calcul avec une clé éphémère et un sel donnés (vecteurs de test de la RFC 8291, annexe A).</summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] userPublicKey, byte[] authSecret, ECDiffieHellman ephemeral, byte[] salt)
    {
        var asPublic = ExportPublic(ephemeral.ExportParameters(false));
        using var user = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = userPublicKey[1..33], Y = userPublicKey[33..65] },
        });
        var ecdhSecret = ephemeral.DeriveRawSecretAgreement(user.PublicKey);

        var keyInfo = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), userPublicKey, asPublic);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        var padded = Concat(plaintext, [0x02]); // délimiteur du dernier enregistrement
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(cek, 16))
        {
            aes.Encrypt(nonce, padded, cipher, tag);
        }

        var header = new byte[16 + 4 + 1 + asPublic.Length];
        salt.CopyTo(header, 0);
        header[16] = unchecked((byte)(RecordSize >> 24));
        header[17] = unchecked((byte)(RecordSize >> 16));
        header[18] = unchecked((byte)(RecordSize >> 8));
        header[19] = unchecked((byte)RecordSize);
        header[20] = (byte)asPublic.Length;
        asPublic.CopyTo(header, 21);
        return Concat(header, cipher, tag);
    }

    /// <summary>En-tête « Authorization: vapid t=…, k=… » (RFC 8292, section 3).</summary>
    internal string AuthorizationHeader(string audience) => $"vapid t={VapidToken(audience)}, k={options.Value.VapidPublicKey}";

    /// <summary>Jeton VAPID (JWT ES256) : audience = origine du service push, valable 12 h.</summary>
    internal string VapidToken(string audience)
    {
        var o = options.Value;
        var pub = Base64Url(o.VapidPublicKey!);
        using var key = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Base64Url(o.VapidPrivateKey!),
            Q = new ECPoint { X = pub[1..33], Y = pub[33..65] },
        });
        var header = ToBase64Url(Encoding.UTF8.GetBytes("""{"typ":"JWT","alg":"ES256"}"""));
        var claims = ToBase64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = audience,
            ["exp"] = clock.GetUtcNow().AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = o.VapidSubject,
        }));
        var signature = key.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{header}.{claims}.{ToBase64Url(signature)}";
    }

    private static byte[] ExportPublic(ECParameters p) => Concat([0x04], p.Q.X!, p.Q.Y!);

    private static byte[] Concat(params byte[][] parts)
    {
        var result = new byte[parts.Sum(p => p.Length)];
        var offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            offset += part.Length;
        }

        return result;
    }

    internal static byte[] Base64Url(string value)
    {
        var s = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    internal static string ToBase64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [LoggerMessage(Level = LogLevel.Warning, Message = "Service push : réponse {Status}, notification gardée dans la cloche.")]
    private partial void LogRejected(int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Service push injoignable : notification gardée dans la cloche.")]
    private partial void LogFailed(Exception ex);
}
