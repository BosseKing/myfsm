using System.Net;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application.Abstractions;

internal interface IIdentityDbContext
{
    DbSet<User> Users { get; }
    DbSet<Session> Sessions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<UserToken> UserTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

internal enum PasswordCheck
{
    Failed,
    Success,
    SuccessRehashNeeded,
}

internal interface IPasswordHasher
{
    string Hash(string password);

    PasswordCheck Verify(string hash, string password);

    /// <summary>Vérification factice à coût identique (utilisateur inconnu) : évite l'énumération par chronométrage.</summary>
    void VerifyDummy(string password);
}

/// <summary>Génération et empreintes des secrets (codes, refresh tokens, invitations).</summary>
internal interface ISecretHasher
{
    /// <summary>Code à 6 chiffres.</summary>
    string GenerateCode();

    /// <summary>Secret aléatoire URL-safe à forte entropie.</summary>
    string GenerateToken();

    /// <summary>HMAC-SHA256 (clé serveur) d'un code court, lié à l'utilisateur et à l'usage.</summary>
    string HashCode(Guid userId, TokenPurpose purpose, string code);

    /// <summary>SHA-256 d'un secret à forte entropie.</summary>
    string HashToken(string token);
}

internal sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

internal interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Guid sessionId);
}

/// <summary>Anti force brute (Redis) : échecs de connexion par e-mail et par IP.</summary>
internal interface ILoginThrottle
{
    /// <summary>Durée restante du blocage, ou null si non bloqué.</summary>
    Task<TimeSpan?> GetLockoutAsync(string email, IPAddress? ipAddress);

    Task RegisterFailureAsync(string email, IPAddress? ipAddress);

    Task ResetAsync(string email);
}

/// <summary>Délai anti-spam entre deux envois de code (Redis).</summary>
internal interface ICodeSendLimiter
{
    /// <summary>Réserve un envoi. Retourne null si autorisé, sinon le délai à attendre.</summary>
    Task<TimeSpan?> TryAcquireAsync(Guid userId, TokenPurpose purpose);
}

/// <summary>
/// Sessions révoquées pendant la durée de vie d'un access token : permet de refuser
/// immédiatement un access token encore valide après logout / suspension / reset.
/// </summary>
internal interface IRevokedSessionStore
{
    Task MarkRevokedAsync(IEnumerable<Guid> sessionIds);

    Task<bool> IsRevokedAsync(Guid sessionId);
}

internal interface IIdentityEmails
{
    Task SendUniversityVerificationCodeAsync(string to, string firstName, string code, TimeSpan validity);

    Task SendPasswordResetCodeAsync(string to, string firstName, string code, TimeSpan validity);

    Task SendInvitationAsync(string to, string firstName, string token, TimeSpan validity);
}
