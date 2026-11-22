using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Paire de tokens émise. Le refresh token part dans un cookie, jamais dans le JSON.</summary>
internal sealed record IssuedTokens(AccessToken AccessToken, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt, User User, Guid SessionId);

/// <summary>Création, rotation et révocation des sessions (refresh tokens par appareil).</summary>
internal sealed class SessionService(
    IIdentityDbContext db,
    ISecretHasher secrets,
    IAccessTokenIssuer accessTokens,
    IRevokedSessionStore revokedSessions,
    IRealtimeSessions realtime,
    IUserContext caller,
    IOptions<AuthOptions> options,
    TimeProvider clock)
{
    private AuthOptions Options => options.Value;

    /// <summary>Ouvre une nouvelle session pour l'appareil courant et enregistre les changements en attente.</summary>
    public async Task<IssuedTokens> StartSessionAsync(User user, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var session = Session.Start(user.Id, caller.UserAgent, caller.IpAddress, now, Options.SessionSlidingLifetime, Options.SessionAbsoluteLifetime);
        var rawToken = secrets.GenerateToken();
        var refreshToken = session.IssueToken(secrets.HashToken(rawToken), now);

        db.Sessions.Add(session);
        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(cancellationToken);

        return new IssuedTokens(accessTokens.Issue(user, session.Id), rawToken, refreshToken.ExpiresAt, user, session.Id);
    }

    /// <summary>
    /// Rotation : l'ancien refresh token est consommé, un nouveau est émis. Si un token déjà
    /// consommé est présenté (vol présumé), toute la session est révoquée.
    /// </summary>
    public async Task<Result<IssuedTokens>> RefreshAsync(string? rawToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var now = clock.GetUtcNow();
        var hash = secrets.HashToken(rawToken);
        var current = await db.RefreshTokens.Include(t => t.Session).FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (current is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var session = current.Session;
        if (current.UsedAt is not null)
        {
            await RevokeSessionAsync(session, "refresh_token_reuse", cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        if (!session.IsActive(now))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == session.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            await RevokeSessionAsync(session, "account_inactive", cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        // Réservation atomique du token : deux refresh simultanés avec le même token → un seul gagne.
        var claimed = await db.RefreshTokens
            .Where(t => t.Id == current.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);
        if (claimed == 0)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var newRawToken = secrets.GenerateToken();
        var next = session.Rotate(current, secrets.HashToken(newRawToken), now, Options.SessionSlidingLifetime, caller.IpAddress);
        db.RefreshTokens.Add(next);
        await db.SaveChangesAsync(cancellationToken);

        return new IssuedTokens(accessTokens.Issue(user, session.Id), newRawToken, next.ExpiresAt, user, session.Id);
    }

    /// <summary>
    /// Réémet une paire de tokens sur la session courante, après un changement des claims
    /// (vérification, changement de classe). Enregistre aussi les changements en attente sur l'utilisateur.
    /// </summary>
    public async Task<IssuedTokens> ReissueAsync(User user, Guid? sessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var session = sessionId is null
            ? null
            : await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == user.Id, cancellationToken);

        if (session is null || !session.IsActive(now))
        {
            return await StartSessionAsync(user, cancellationToken);
        }

        var rawToken = secrets.GenerateToken();
        session.Touch(now, Options.SessionSlidingLifetime, caller.IpAddress);
        var next = session.IssueToken(secrets.HashToken(rawToken), now);
        db.RefreshTokens.Add(next);
        await db.SaveChangesAsync(cancellationToken);

        // Les anciens tokens de la session sont consommés une fois le nouveau enregistré.
        await db.RefreshTokens
            .Where(t => t.SessionId == session.Id && t.Id != next.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

        return new IssuedTokens(accessTokens.Issue(user, session.Id), rawToken, next.ExpiresAt, user, session.Id);
    }

    /// <summary>Déconnexion de l'appareil qui présente ce refresh token. Silencieux si inconnu.</summary>
    public async Task LogoutAsync(string? rawToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return;
        }

        var hash = secrets.HashToken(rawToken);
        var token = await db.RefreshTokens.Include(t => t.Session).FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is not null)
        {
            await RevokeSessionAsync(token.Session, "logout", cancellationToken);
        }
    }

    public Task<int> RevokeAllAsync(Guid userId, string reason, CancellationToken cancellationToken) =>
        RevokeAllExceptAsync(userId, keepSessionId: null, reason, cancellationToken);

    public async Task<int> RevokeAllExceptAsync(Guid userId, Guid? keepSessionId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var sessions = await db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now && s.Id != keepSessionId)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(reason, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await revokedSessions.MarkRevokedAsync(sessions.Select(s => s.Id));
        // Temps réel : les connexions de ces sessions sont fermées immédiatement.
        realtime.Disconnect(sessions.Select(s => s.Id));
        return sessions.Count;
    }

    private async Task RevokeSessionAsync(Session session, string reason, CancellationToken cancellationToken)
    {
        if (session.Revoke(reason, clock.GetUtcNow()))
        {
            await db.SaveChangesAsync(cancellationToken);
            await revokedSessions.MarkRevokedAsync([session.Id]);
            realtime.Disconnect([session.Id]);
        }
    }
}
