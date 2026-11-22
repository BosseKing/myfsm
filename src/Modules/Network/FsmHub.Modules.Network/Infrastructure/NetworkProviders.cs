using System.Security.Cryptography;
using System.Text;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FsmHub.Modules.Network.Infrastructure;

internal sealed class BlockList(People people) : IBlockList
{
    public async Task<IReadOnlySet<Guid>> HiddenForAsync(Guid viewerId, CancellationToken cancellationToken = default) =>
        await people.HiddenAsync(viewerId, cancellationToken);
}

internal sealed class ProfileDirectory(People people) : IProfileDirectory
{
    public async Task<IReadOnlyDictionary<Guid, ProfileCard>> CardsAsync(Guid viewerId, IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var cards = await people.CardsAsync(viewerId, userIds, cancellationToken);
        return cards.Values.Where(c => c.Handle is not null).ToDictionary(c => c.UserId, c => new ProfileCard(c.UserId, c.Handle!, c.AvatarUrl));
    }
}

internal sealed class PostingSuspension(INetworkDb db, TimeProvider clock) : IPostingSuspension
{
    public async Task<PostingBan?> ActiveAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var row = await db.Profiles.AsNoTracking().Where(p => p.UserId == userId && p.PostingSuspendedUntil > now)
            .Select(p => new { p.PostingSuspendedUntil, p.PostingSuspensionReason }).FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new PostingBan(row.PostingSuspendedUntil!.Value, row.PostingSuspensionReason);
    }
}

internal sealed class NetworkFeed(NetworkPostService posts) : INetworkFeed
{
    public async Task<IReadOnlyList<NetworkPost>> GetPostsAsync(Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default)
    {
        try
        {
            return await posts.FeedAsync(viewerId, since, before, take, cancellationToken);
        }
        catch (NetworkException)
        {
            return []; // compte non vérifié : pas de publications du réseau
        }
    }

    public Task<int> CountNewAsync(Guid viewerId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        posts.CountNewAsync(viewerId, since, cancellationToken);
}

/// <summary>
/// Cookie média : jeton signé (HMAC-SHA256, clé dérivée de la clé JWT), valable 24 h, HttpOnly, SameSite=Strict,
/// limité à /media. Les photos et images sont ainsi servies sans lien signé à chaque affichage, gardées en cache par le
/// navigateur (adresse versionnée) et réservées aux comptes connectés.
/// </summary>
internal sealed class MediaTokens(IConfiguration configuration, TimeProvider clock)
{
    public const string CookieName = "fsmhub_media";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private byte[] Key => SHA256.HashData(Encoding.UTF8.GetBytes("myfsm-media-cookie:" + (configuration["Jwt:SigningKey"] is { Length: > 0 } k
        ? k : throw new InvalidOperationException("Jwt:SigningKey manquant."))));

    public bool Secure => !bool.TryParse(configuration["Auth:RefreshCookie:Secure"], out var secure) || secure;

    public string? Domain => configuration["Auth:RefreshCookie:Domain"] is { Length: > 0 } d ? d : null;

    public string Issue(Guid userId)
    {
        var expires = clock.GetUtcNow().Add(Lifetime).ToUnixTimeSeconds();
        var payload = $"{userId:N}.{expires}";
        return $"{payload}.{Sign(payload)}";
    }

    public bool Validate(string? token)
    {
        var parts = token?.Split('.') ?? [];
        if (parts.Length != 3 || !Guid.TryParseExact(parts[0], "N", out _) || !long.TryParse(parts[1], out var expires))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Sign($"{parts[0]}.{parts[1]}"));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(parts[2]))
            && DateTimeOffset.FromUnixTimeSeconds(expires) > clock.GetUtcNow();
    }

    private string Sign(string payload) =>
        Convert.ToBase64String(HMACSHA256.HashData(Key, Encoding.UTF8.GetBytes(payload))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
