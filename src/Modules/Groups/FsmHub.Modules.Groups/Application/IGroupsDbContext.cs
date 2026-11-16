using FsmHub.Modules.Groups.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Groups.Application;

internal interface IGroupsDbContext
{
    DbSet<StudentGroup> Groups { get; }

    DbSet<GroupSyncRun> SyncRuns { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
