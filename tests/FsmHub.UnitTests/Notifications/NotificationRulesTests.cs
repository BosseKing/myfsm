using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using FsmHub.Modules.Notifications.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.UnitTests.Notifications;

public sealed class NotificationRulesTests
{
    private static readonly TimeZoneInfo Tunis = NotificationRules.Tunis;

    private static DateTimeOffset TunisTime(int hour, int minute = 0) =>
        new DateTimeOffset(new DateTime(2026, 11, 20, hour, minute, 0), Tunis.GetUtcOffset(new DateTime(2026, 11, 20, hour, minute, 0))).ToUniversalTime();

    [Theory]
    [InlineData(22, 0, true)]
    [InlineData(23, 30, true)]
    [InlineData(3, 0, true)]
    [InlineData(6, 59, true)]
    [InlineData(7, 0, false)]
    [InlineData(12, 0, false)]
    [InlineData(21, 59, false)]
    public void Default_quiet_hours_are_22_to_7_in_Tunis(int hour, int minute, bool quiet) =>
        Assert.Equal(quiet, NotificationRules.IsQuiet(null, TunisTime(hour, minute)));

    [Fact]
    public void Quiet_hours_can_be_changed_or_disabled()
    {
        var custom = new NotificationSettings { QuietStart = new TimeOnly(13, 0), QuietEnd = new TimeOnly(14, 0) };
        Assert.True(NotificationRules.IsQuiet(custom, TunisTime(13, 30)));
        Assert.False(NotificationRules.IsQuiet(custom, TunisTime(23, 0)));
        Assert.False(NotificationRules.IsQuiet(new NotificationSettings { QuietEnabled = false }, TunisTime(23, 0)));
    }

    [Fact]
    public void A_deferred_push_is_due_at_the_end_of_the_quiet_hours()
    {
        Assert.Equal(TunisTime(7).AddDays(1), NotificationRules.QuietEndAfter(null, TunisTime(23, 15)));
        Assert.Equal(TunisTime(7), NotificationRules.QuietEndAfter(null, TunisTime(2, 0)));
    }

    [Fact]
    public void Default_push_categories_and_categories_that_cannot_be_disabled()
    {
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.DemandesConnexion));
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.Invitations));
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.Commentaires));
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.AnnoncesImportantes));
        Assert.Equal(DeliveryMode.Push, NotificationRules.DefaultMode(NotificationCategory.Rappels));
        Assert.Equal(DeliveryMode.Appli, NotificationRules.DefaultMode(NotificationCategory.ActiviteReseau));
        Assert.Equal(DeliveryMode.Appli, NotificationRules.DefaultMode(NotificationCategory.Annonces));

        var off = new NotificationSettings { Modes = new() { ["Compte"] = "Desactive", ["Moderation"] = "Desactive", ["Annonces"] = "Desactive" } };
        Assert.Equal(DeliveryMode.Appli, NotificationRules.ModeOf(off, NotificationCategory.Compte));
        Assert.Equal(DeliveryMode.Appli, NotificationRules.ModeOf(off, NotificationCategory.Moderation));
        Assert.Equal(DeliveryMode.Desactive, NotificationRules.ModeOf(off, NotificationCategory.Annonces));
        Assert.Equal(NotificationCategory.AnnoncesImportantes, NotificationRules.CategoryOf(NotificationKind.Announcement, important: true));
    }

    [Fact]
    public void Grouped_texts()
    {
        Assert.Equal("Yasmine Verifiee a aimé ta publication", NotificationTexts.Compose(NotificationKind.PostLiked, ["Yasmine Verifiee"], 1, 1, new Dictionary<string, string>()));
        Assert.Equal("Yasmine Verifiee et 4 autres ont aimé ta publication", NotificationTexts.Compose(NotificationKind.PostLiked, ["Yasmine Verifiee", "Rania"], 5, 5, new Dictionary<string, string>()));
        Assert.Equal("3 nouveaux éléments à modérer (réseau)", NotificationTexts.Compose(NotificationKind.ModerationQueue, [], 0, 3, new Dictionary<string, string> { ["where"] = "réseau" }));
        Assert.Equal("Ta demande de création du club Échecs est refusée : nom trop proche",
            NotificationTexts.Compose(NotificationKind.ClubRequestRefused, [], 0, 1, new Dictionary<string, string> { ["community"] = "Échecs", ["reason"] = "nom trop proche" }));
    }

    [Fact]
    public void Pushes_of_secret_groups_are_neutral()
    {
        var (_, body) = NotificationTexts.Push(NotificationKind.GroupPost, "Karim a publié dans Projet secret", secret: true);
        Assert.Equal("Nouvelle publication dans un de tes groupes", body);
        Assert.DoesNotContain("secret", NotificationTexts.Push(NotificationKind.GroupInvitation, "Karim t'invite à rejoindre Projet secret", secret: true).Body, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Web Push (RFC 8291 / 8292) ----------

    [Fact]
    public void The_push_payload_is_decryptable_by_the_browser_keys()
    {
        // Clés du navigateur (abonnement) : paire P-256 et secret d'authentification de 16 octets.
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var bp = browser.ExportParameters(false);
        var uaPublic = new byte[] { 0x04 }.Concat(bp.Q.X!).Concat(bp.Q.Y!).ToArray();
        var auth = RandomNumberGenerator.GetBytes(16);
        var message = Encoding.UTF8.GetBytes("""{"title":"myFsm","body":"Rania veut se connecter avec toi"}""");

        var body = WebPushSender.Encrypt(message, uaPublic, auth);

        // Déchiffrement côté navigateur, d'après la RFC 8291.
        var salt = body[..16];
        var recordSize = (body[16] << 24) | (body[17] << 16) | (body[18] << 8) | body[19];
        Assert.Equal(4096, recordSize);
        var idLength = body[20];
        var asPublic = body[21..(21 + idLength)];
        var cipher = body[(21 + idLength)..];
        using var server = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = asPublic[1..33], Y = asPublic[33..65] } });
        var secret = browser.DeriveRawSecretAgreement(server.PublicKey);
        var keyInfo = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(uaPublic).Concat(asPublic).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth, keyInfo);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var plain = new byte[cipher.Length - 16];
        using (var aes = new AesGcm(cek, 16))
        {
            aes.Decrypt(nonce, cipher[..^16], cipher[^16..], plain);
        }

        Assert.Equal(0x02, plain[^1]); // délimiteur du dernier enregistrement
        Assert.Equal(message, plain[..^1]);
    }

    [Fact]
    public void The_vapid_token_is_a_valid_ES256_jwt_for_the_push_service()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(true);
        var options = new PushOptions
        {
            VapidPublicKey = WebPushSender.ToBase64Url([0x04, .. p.Q.X!, .. p.Q.Y!]),
            VapidPrivateKey = WebPushSender.ToBase64Url(p.D!),
            VapidSubject = "mailto:contact@example.com",
        };
        var sender = new WebPushSender(null!, Options.Create(options), TimeProvider.System, NullLogger<WebPushSender>.Instance);

        var token = sender.VapidToken("https://fcm.googleapis.com");
        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), WebPushSender.Base64Url(parts[2]),
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        var claims = JsonDocument.Parse(WebPushSender.Base64Url(parts[1])).RootElement;
        Assert.Equal("https://fcm.googleapis.com", claims.GetProperty("aud").GetString());
        Assert.Equal("mailto:contact@example.com", claims.GetProperty("sub").GetString());
        Assert.True(sender.Available);
    }
}
