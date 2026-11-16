using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Vérification du statut d'étudiant FSM par code envoyé sur l'adresse universitaire.</summary>
internal sealed class UniversityVerificationService(
    IIdentityDbContext db,
    ISecretHasher secrets,
    ICodeSendLimiter sendLimiter,
    IIdentityEmails emails,
    SessionService sessions,
    IUserContext caller,
    TimeProvider clock)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    public const int MaxAttempts = 5;
    private const TokenPurpose Purpose = TokenPurpose.UniversityEmailVerification;

    public async Task<Result<VerificationCodeSentResponse>> SendCodeAsync(
        Guid userId, StartUniversityVerificationRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.IsVerified)
        {
            return IdentityErrors.AlreadyVerified;
        }

        if (!user.IsStudent)
        {
            return IdentityErrors.NotAStudent;
        }

        var universityEmail = EmailRules.Normalize(request.UniversityEmail);
        if (await db.Users.AnyAsync(u => u.UniversityEmail == universityEmail && u.Id != userId, cancellationToken))
        {
            return IdentityErrors.UniversityEmailTaken;
        }

        if (await sendLimiter.TryAcquireAsync(userId, Purpose) is { } retryAfter)
        {
            return IdentityErrors.CodeResendTooSoon(retryAfter);
        }

        var now = clock.GetUtcNow();
        await InvalidatePendingCodesAsync(userId, now, cancellationToken);

        var code = secrets.GenerateCode();
        var token = UserToken.Issue(userId, Purpose, universityEmail, secrets.HashCode(userId, Purpose, code), now, CodeLifetime, MaxAttempts);
        db.UserTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);

        await emails.SendUniversityVerificationCodeAsync(universityEmail, user.FirstName, code, CodeLifetime);
        return new VerificationCodeSentResponse(token.ExpiresAt, now + CodeSendLimits.Cooldown);
    }

    public async Task<Result<IssuedTokens>> ConfirmAsync(
        Guid userId, ConfirmUniversityVerificationRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.IsVerified)
        {
            return IdentityErrors.AlreadyVerified;
        }

        var token = await db.UserTokens
            .Where(t => t.UserId == userId && t.Purpose == Purpose && t.ConsumedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (token is null)
        {
            return IdentityErrors.NoPendingCode;
        }

        var now = clock.GetUtcNow();
        var result = token.Check(secrets.HashCode(userId, Purpose, request.Code.Trim()), now);
        if (result != TokenCheckResult.Success)
        {
            await db.SaveChangesAsync(cancellationToken); // conserve le compteur d'essais
            return result switch
            {
                TokenCheckResult.Expired => IdentityErrors.CodeExpired,
                TokenCheckResult.TooManyAttempts => IdentityErrors.CodeAttemptsExceeded,
                TokenCheckResult.AlreadyUsed => IdentityErrors.NoPendingCode,
                _ => IdentityErrors.InvalidCode(token.RemainingAttempts),
            };
        }

        if (await db.Users.AnyAsync(u => u.UniversityEmail == token.Target && u.Id != userId, cancellationToken))
        {
            await db.SaveChangesAsync(cancellationToken);
            return IdentityErrors.UniversityEmailTaken;
        }

        var verified = user.VerifyWithUniversityEmail(token.Target, now);
        if (!verified.IsSuccess)
        {
            return verified.Error;
        }

        try
        {
            // Nouveaux tokens : le claim "verified" change.
            return await sessions.ReissueAsync(user, caller.SessionId, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return IdentityErrors.UniversityEmailTaken;
        }
    }

    private Task InvalidatePendingCodesAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.UserTokens
            .Where(t => t.UserId == userId && t.Purpose == Purpose && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);
}

internal static class CodeSendLimits
{
    /// <summary>Délai minimal entre deux envois de code.</summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    /// <summary>Plafond d'envois par utilisateur et par usage sur 24 h (limite le contournement du compteur d'essais).</summary>
    public const int MaxPerDay = 10;
}
