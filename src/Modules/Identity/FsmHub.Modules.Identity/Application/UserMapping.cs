using System.Data.Common;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

internal static class UserMapping
{
    public static CurrentUserResponse ToCurrentUser(this User user, GroupInfo? group, DateTimeOffset now)
    {
        var decision = user.IsStudent ? user.EvaluateGroupChange(now) : new GroupChangeDecision(false, null);
        return new CurrentUserResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Role,
            user.Status,
            user.IsVerified,
            user.VerificationMethod,
            user.UniversityEmail,
            group is null ? null : new UserGroupResponse(group.Id, group.FullName),
            user.MustReselectGroup,
            decision.IsAllowed,
            decision.NextAllowedAt,
            user.MustChangePassword,
            user.HideFromSearch);
    }

    public static AdminUserResponse ToAdminUser(this User user, GroupInfo? group) =>
        new(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Role,
            user.Status,
            user.IsVerified,
            user.VerificationMethod,
            user.VerifiedByUserId,
            user.UniversityEmail,
            group is null ? null : new UserGroupResponse(group.Id, group.FullName),
            user.MustReselectGroup,
            user.CreatedAt,
            user.LastLoginAt);

    public static ClassmateResponse ToClassmate(this User user) =>
        new(user.Id, user.FirstName, user.LastName, user.Role, user.IsVerified, user.VerificationMethod, user.CreatedAt);

    /// <summary>Violation d'une contrainte d'unicité PostgreSQL (SQLSTATE 23505).</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is DbException { SqlState: "23505" };
}
