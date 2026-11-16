namespace FsmHub.Modules.Groups.Contracts;

public sealed record GroupInfo(Guid Id, string FullName, bool IsActive);

/// <summary>Accès en lecture aux classes, utilisable par les autres modules.</summary>
public interface IGroupLookup
{
    Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, GroupInfo>> FindManyAsync(IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default);
}
