using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace FsmHub.Modules.Network.Application;

/// <summary>Accès aux données du schéma network (implémenté par NetworkDbContext).</summary>
internal interface INetworkDb
{
    DbSet<Profile> Profiles { get; }
    DbSet<Connection> Connections { get; }
    DbSet<ConnectionRequest> Requests { get; }
    DbSet<Block> Blocks { get; }
    DbSet<Post> Posts { get; }
    DbSet<PostImage> Images { get; }
    DbSet<PostLike> Likes { get; }
    DbSet<Comment> Comments { get; }
    DbSet<Report> Reports { get; }
    DbSet<ModerationEntry> Log { get; }
    ChangeTracker ChangeTracker { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
