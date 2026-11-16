using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Comptes Enseignant / Admin : créés par un admin, activés via un lien valable 7 jours.</summary>
internal sealed class InvitationService(
    IIdentityDbContext db,
    IPasswordHasher passwords,
    ISecretHasher secrets,
    IIdentityEmails emails,
    TimeProvider clock)
{
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);
    private const TokenPurpose Purpose = TokenPurpose.Invitation;

    public async Task<Result<AdminUserResponse>> InviteAsync(InviteUserRequest request, CancellationToken cancellationToken)
    {
        var email = EmailRules.Normalize(request.Email);
        if (EmailRules.IsUniversityEmail(email))
        {
            return IdentityErrors.UniversityEmailAsPersonalEmail;
        }

        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return IdentityErrors.EmailTaken;
        }

        var now = clock.GetUtcNow();
        var user = User.CreateInvited(request.FirstName, request.LastName, email, request.Role, now);
        db.Users.Add(user);
        var rawToken = AddInvitationToken(user, now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return IdentityErrors.EmailTaken;
        }

        await emails.SendInvitationAsync(user.Email, user.FirstName, rawToken, InvitationLifetime);
        return user.ToAdminUser(null);
    }

    public async Task<Result> ResendAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.Status != UserStatus.PendingInvitation)
        {
            return IdentityErrors.InvitationAlreadyAccepted;
        }

        var now = clock.GetUtcNow();
        await db.UserTokens
            .Where(t => t.UserId == userId && t.Purpose == Purpose && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);

        var rawToken = AddInvitationToken(user, now);
        await db.SaveChangesAsync(cancellationToken);
        await emails.SendInvitationAsync(user.Email, user.FirstName, rawToken, InvitationLifetime);
        return Result.Success();
    }

    public async Task<Result> AcceptAsync(AcceptInvitationRequest request, CancellationToken cancellationToken)
    {
        var hash = secrets.HashToken(request.Token.Trim());
        var token = await db.UserTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == Purpose, cancellationToken);
        if (token is null)
        {
            return IdentityErrors.InvalidInvitation;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == token.UserId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.InvalidInvitation;
        }

        var now = clock.GetUtcNow();
        if (token.Check(hash, now) != TokenCheckResult.Success)
        {
            return IdentityErrors.InvalidInvitation;
        }

        var accepted = user.AcceptInvitation(passwords.Hash(request.Password), now);
        if (!accepted.IsSuccess)
        {
            return accepted;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private string AddInvitationToken(User user, DateTimeOffset now)
    {
        var rawToken = secrets.GenerateToken();
        db.UserTokens.Add(UserToken.Issue(user.Id, Purpose, user.Email, secrets.HashToken(rawToken), now, InvitationLifetime, maxAttempts: 1));
        return rawToken;
    }
}
