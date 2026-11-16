using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

internal sealed class GroupSelectionService(
    IIdentityDbContext db,
    IGroupLookup groups,
    SessionService sessions,
    IUserContext caller,
    TimeProvider clock)
{
    /// <summary>Change la classe de l'étudiant et réémet les tokens (group_id est dans le JWT).</summary>
    public async Task<Result<IssuedTokens>> ChangeGroupAsync(Guid userId, ChangeGroupRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (!user.IsStudent)
        {
            return IdentityErrors.GroupNotApplicable;
        }

        var group = await groups.FindAsync(request.GroupId, cancellationToken);
        if (group is not { IsSelectable: true })
        {
            return IdentityErrors.InvalidGroup;
        }

        var changed = user.ChangeGroup(group.Id, clock.GetUtcNow());
        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        return await sessions.ReissueAsync(user, caller.SessionId, cancellationToken);
    }
}
