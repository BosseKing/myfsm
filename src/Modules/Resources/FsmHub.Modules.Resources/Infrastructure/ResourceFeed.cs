using FsmHub.Modules.Resources.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>Regroupement par matière et par jour (heure de Tunis), calculé par PostgreSQL.</summary>
internal sealed class ResourceFeed(ResourcesDbContext db) : IResourceFeed
{
    public async Task<SharedResourcePage> SharedByAsync(Guid uploaderId, int take, CancellationToken cancellationToken = default)
    {
        var query = db.Resources.AsNoTracking().Where(r => r.UploaderId == uploaderId && !r.Anonymous && r.Status == Domain.ResourceStatus.Visible);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(r => r.CreatedAt).Take(take)
            .Select(r => new { r.Id, r.Title, r.Type, r.SubjectName, r.Program, r.Level, r.CreatedAt })
            .ToListAsync(cancellationToken);
        return new SharedResourcePage(
            items.Select(r => new SharedResource(r.Id, r.Title, r.Type.ToString(), r.SubjectName, r.Program, r.Level, r.CreatedAt)).ToList(), total);
    }

    public async Task<IReadOnlyList<ResourceFeedGroup>> GetGroupsAsync(
        string program, int level, Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default)
    {
        var upper = before ?? DateTimeOffset.MaxValue.ToUniversalTime();
        var rows = await db.Database.SqlQuery<FeedRow>($"""
            SELECT subject_key, max(subject_name) AS subject_name,
                   (created_at AT TIME ZONE 'Africa/Tunis')::date AS day,
                   count(*)::int AS count,
                   (count(*) FILTER (WHERE created_at > {since} AND uploader_id <> {viewerId}))::int AS new_count,
                   max(created_at) AS latest_at,
                   (array_agg(title ORDER BY created_at DESC))[1:3] AS latest_titles
            FROM resources.resources
            WHERE program = {program} AND level = {level} AND status = 'Visible'
            GROUP BY subject_key, day
            HAVING max(created_at) < {upper}
            ORDER BY latest_at DESC
            LIMIT {take}
            """).ToListAsync(cancellationToken);

        return rows.Select(r => new ResourceFeedGroup(program, level, r.SubjectKey, r.SubjectName, r.Day, r.Count, r.NewCount,
            r.LatestAt, r.LatestTitles)).ToList();
    }

    public Task<int> CountNewAsync(string program, int level, Guid viewerId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.Resources.CountAsync(r => r.Program == program && r.Level == level && r.Status == Domain.ResourceStatus.Visible
            && r.CreatedAt > since && r.UploaderId != viewerId, cancellationToken);

    /// <summary>Colonnes renvoyées par la requête (noms en snake_case, convention du contexte).</summary>
    internal sealed class FeedRow
    {
        public string SubjectKey { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public DateOnly Day { get; set; }
        public int Count { get; set; }
        public int NewCount { get; set; }
        public DateTimeOffset LatestAt { get; set; }
        public string[] LatestTitles { get; set; } = [];
    }
}
