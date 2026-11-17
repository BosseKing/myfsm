using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

internal sealed class AuthService(
    IIdentityDbContext db,
    IPasswordHasher passwords,
    ILoginThrottle throttle,
    IGroupLookup groups,
    SessionService sessions,
    IUserContext caller,
    TimeProvider clock)
{
    public async Task<Result<IssuedTokens>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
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

        var group = await groups.FindAsync(request.GroupId, cancellationToken);
        if (group is not { IsSelectable: true })
        {
            return IdentityErrors.InvalidGroup;
        }

        var user = User.RegisterStudent(
            request.FirstName, request.LastName, email, passwords.Hash(request.Password), group.Id, clock.GetUtcNow());
        db.Users.Add(user);

        try
        {
            // L'inscription connecte directement l'étudiant (accès limité tant qu'il n'est pas vérifié).
            return await sessions.StartSessionAsync(user, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return IdentityErrors.EmailTaken;
        }
    }

    public async Task<Result<IssuedTokens>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = EmailRules.Normalize(request.Email);
        var ip = caller.IpAddress;

        if (await throttle.GetLockoutAsync(email, ip) is { } lockout)
        {
            return IdentityErrors.TooManyLoginAttempts(lockout);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user?.PasswordHash is null)
        {
            passwords.VerifyDummy(request.Password);
            await throttle.RegisterFailureAsync(email, ip);
            return IdentityErrors.InvalidCredentials;
        }

        var check = passwords.Verify(user.PasswordHash, request.Password);
        if (check == PasswordCheck.Failed)
        {
            await throttle.RegisterFailureAsync(email, ip);
            return IdentityErrors.InvalidCredentials;
        }

        if (user.Status == UserStatus.Suspended)
        {
            return IdentityErrors.AccountSuspended;
        }

        var now = clock.GetUtcNow();
        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            user.RehashPassword(passwords.Hash(request.Password));
        }

        user.RecordLogin(now);
        await throttle.ResetAsync(email);
        return await sessions.StartSessionAsync(user, cancellationToken);
    }

    /// <summary>
    /// Changement de mot de passe par l'utilisateur connecté (obligatoire pour l'admin initial).
    /// Les autres appareils sont déconnectés ; la session courante reçoit de nouveaux tokens.
    /// </summary>
    public async Task<Result<IssuedTokens>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user?.PasswordHash is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (await throttle.GetLockoutAsync(user.Email, caller.IpAddress) is { } lockout)
        {
            return IdentityErrors.TooManyLoginAttempts(lockout);
        }

        if (passwords.Verify(user.PasswordHash, request.CurrentPassword) == PasswordCheck.Failed)
        {
            await throttle.RegisterFailureAsync(user.Email, caller.IpAddress);
            return IdentityErrors.InvalidCurrentPassword;
        }

        user.SetNewPassword(passwords.Hash(request.NewPassword), clock.GetUtcNow());
        var tokens = await sessions.ReissueAsync(user, caller.SessionId, cancellationToken);
        await sessions.RevokeAllExceptAsync(user.Id, tokens.SessionId, "password_changed", cancellationToken);
        return tokens;
    }

    public async Task<Result<CurrentUserResponse>> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var group = user.GroupId is { } groupId ? await groups.FindAsync(groupId, cancellationToken) : null;
        return user.ToCurrentUser(group, clock.GetUtcNow());
    }

    public async Task<CurrentUserResponse> ToResponseAsync(User user, CancellationToken cancellationToken)
    {
        var group = user.GroupId is { } groupId ? await groups.FindAsync(groupId, cancellationToken) : null;
        return user.ToCurrentUser(group, clock.GetUtcNow());
    }
}
