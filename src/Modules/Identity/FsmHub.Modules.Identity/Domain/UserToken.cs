using System.Security.Cryptography;
using System.Text;

namespace FsmHub.Modules.Identity.Domain;

public enum TokenCheckResult
{
    Success,
    Invalid,
    Expired,
    TooManyAttempts,
    AlreadyUsed,
}

/// <summary>
/// Code ou lien à usage unique (vérification universitaire, mot de passe oublié, invitation).
/// Seule l'empreinte est stockée. Chaque essai (réussi ou non) est compté.
/// </summary>
public sealed class UserToken
{
    private UserToken()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public TokenPurpose Purpose { get; private set; }

    /// <summary>Adresse à laquelle le code a été envoyé.</summary>
    public string Target { get; private set; } = null!;

    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }

    /// <summary>Utilisé avec succès, ou invalidé par l'envoi d'un nouveau code.</summary>
    public DateTimeOffset? ConsumedAt { get; private set; }

    public int RemainingAttempts => Math.Max(0, MaxAttempts - AttemptCount);

    public static UserToken Issue(
        Guid userId, TokenPurpose purpose, string target, string tokenHash, DateTimeOffset now, TimeSpan lifetime, int maxAttempts) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Purpose = purpose,
            Target = target,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now + lifetime,
            MaxAttempts = maxAttempts,
        };

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && now < ExpiresAt && AttemptCount < MaxAttempts;

    public TokenCheckResult Check(string candidateHash, DateTimeOffset now)
    {
        if (ConsumedAt is not null)
        {
            return TokenCheckResult.AlreadyUsed;
        }

        if (now >= ExpiresAt)
        {
            return TokenCheckResult.Expired;
        }

        if (AttemptCount >= MaxAttempts)
        {
            return TokenCheckResult.TooManyAttempts;
        }

        AttemptCount++;

        if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(candidateHash), Encoding.ASCII.GetBytes(TokenHash)))
        {
            ConsumedAt = now;
            return TokenCheckResult.Success;
        }

        return AttemptCount >= MaxAttempts ? TokenCheckResult.TooManyAttempts : TokenCheckResult.Invalid;
    }

    public void Invalidate(DateTimeOffset now) => ConsumedAt ??= now;
}
