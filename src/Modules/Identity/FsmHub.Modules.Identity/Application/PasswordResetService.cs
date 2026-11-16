using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>
/// Mot de passe oublié : code par e-mail (1 h), accepté sur l'e-mail personnel ou sur l'adresse
/// universitaire vérifiée. Les réponses ne révèlent jamais si un compte existe.
/// </summary>
internal sealed class PasswordResetService(
    IIdentityDbContext db,
    IPasswordHasher passwords,
    ISecretHasher secrets,
    ICodeSendLimiter sendLimiter,
    ILoginThrottle throttle,
    IIdentityEmails emails,
    SessionService sessions,
    TimeProvider clock)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(1);
    public const int MaxAttempts = 5;
    private const TokenPurpose Purpose = TokenPurpose.PasswordReset;

    /// <summary>Toujours « succès » pour l'appelant (202), qu'un compte existe ou non.</summary>
    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var address = EmailRules.Normalize(request.Email);
        var user = await FindByAnyEmailAsync(address, cancellationToken);
        if (user is not { Status: UserStatus.Active })
        {
            return;
        }

        if (await sendLimiter.TryAcquireAsync(user.Id, Purpose) is not null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        await db.UserTokens
            .Where(t => t.UserId == user.Id && t.Purpose == Purpose && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);

        var code = secrets.GenerateCode();
        db.UserTokens.Add(UserToken.Issue(user.Id, Purpose, address, secrets.HashCode(user.Id, Purpose, code), now, CodeLifetime, MaxAttempts));
        await db.SaveChangesAsync(cancellationToken);

        // Le code part à l'adresse saisie (personnelle ou universitaire).
        await emails.SendPasswordResetCodeAsync(address, user.FirstName, code, CodeLifetime);
    }

    public async Task<Result> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var address = EmailRules.Normalize(request.Email);
        var user = await FindByAnyEmailAsync(address, cancellationToken);
        if (user is not { Status: UserStatus.Active })
        {
            return IdentityErrors.InvalidOrExpiredResetCode;
        }

        var token = await db.UserTokens
            .Where(t => t.UserId == user.Id && t.Purpose == Purpose && t.ConsumedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (token is null)
        {
            return IdentityErrors.InvalidOrExpiredResetCode;
        }

        var now = clock.GetUtcNow();
        if (token.Check(secrets.HashCode(user.Id, Purpose, request.Code.Trim()), now) != TokenCheckResult.Success)
        {
            await db.SaveChangesAsync(cancellationToken);
            return IdentityErrors.InvalidOrExpiredResetCode;
        }

        user.SetNewPassword(passwords.Hash(request.NewPassword), now);
        await db.SaveChangesAsync(cancellationToken);

        await sessions.RevokeAllAsync(user.Id, "password_reset", cancellationToken);
        await throttle.ResetAsync(user.Email);
        return Result.Success();
    }

    /// <summary>L'e-mail personnel est prioritaire si une même adresse correspond à deux comptes.</summary>
    private Task<User?> FindByAnyEmailAsync(string address, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.Email == address || u.UniversityEmail == address)
            .OrderBy(u => u.Email == address ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);
}
