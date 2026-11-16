using System.Net;

namespace FsmHub.Modules.Identity.Domain;

/// <summary>
/// Session d'un appareil. Durée glissante (prolongée à chaque refresh) plafonnée par une durée
/// de vie absolue (reconnexion obligatoire ensuite).
/// </summary>
public sealed class Session
{
    private Session()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string? UserAgent { get; private set; }
    public IPAddress? IpAddress { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastUsedAt { get; private set; }

    /// <summary>Expiration glissante courante (toujours ≤ <see cref="AbsoluteExpiresAt"/>).</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset AbsoluteExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }

    public static Session Start(
        Guid userId, string? userAgent, IPAddress? ipAddress, DateTimeOffset now, TimeSpan slidingLifetime, TimeSpan absoluteLifetime)
    {
        var absolute = now + absoluteLifetime;
        return new Session
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            UserAgent = userAgent,
            IpAddress = ipAddress,
            CreatedAt = now,
            LastUsedAt = now,
            AbsoluteExpiresAt = absolute,
            ExpiresAt = Min(now + slidingLifetime, absolute),
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Émet un refresh token rattaché à la session (expire avec elle).</summary>
    public RefreshToken IssueToken(string tokenHash, DateTimeOffset now) =>
        RefreshToken.Create(Id, tokenHash, now, ExpiresAt);

    /// <summary>Rotation : l'ancien token est consommé, la session prolongée, un nouveau token émis.</summary>
    public RefreshToken Rotate(RefreshToken current, string newTokenHash, DateTimeOffset now, TimeSpan slidingLifetime, IPAddress? ipAddress)
    {
        if (current.SessionId != Id)
        {
            throw new InvalidOperationException("Ce refresh token n'appartient pas à cette session.");
        }

        current.MarkUsed(now);
        Touch(now, slidingLifetime, ipAddress);
        return IssueToken(newTokenHash, now);
    }

    public void Touch(DateTimeOffset now, TimeSpan slidingLifetime, IPAddress? ipAddress = null)
    {
        LastUsedAt = now;
        ExpiresAt = Min(now + slidingLifetime, AbsoluteExpiresAt);
        IpAddress = ipAddress ?? IpAddress;
    }

    public bool Revoke(string reason, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return false;
        }

        RevokedAt = now;
        RevokedReason = reason;
        return true;
    }

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}

public sealed class RefreshToken
{
    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public Session Session { get; private set; } = null!;

    /// <summary>SHA-256 du token (le token en clair n'est jamais stocké).</summary>
    public string TokenHash { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Renseigné lors de la rotation. Un token déjà utilisé présenté à nouveau = vol présumé.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    internal static RefreshToken Create(Guid sessionId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            SessionId = sessionId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        };

    internal void MarkUsed(DateTimeOffset now) => UsedAt ??= now;
}
