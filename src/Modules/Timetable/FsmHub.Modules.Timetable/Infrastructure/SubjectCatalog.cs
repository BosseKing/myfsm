using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Matières d'une filière et d'un niveau : celles des séances des classes de ce niveau dans l'emploi du temps
/// en vigueur. Le type (CR / TD / TP) est déjà retiré du nom à l'import, donc « Algèbre1 CR » et « Algèbre1 TD »
/// ne font qu'une matière. Résultat gardé en mémoire par version (il ne change qu'à une nouvelle synchro).
/// </summary>
internal sealed class SubjectCatalog(
    IClassTimetableStore store, IGroupLookup groups, TimetableDbContext db, IMemoryCache memory) : ISubjectCatalog
{
    public async Task<IReadOnlyList<SubjectInfo>> GetSubjectsAsync(string program, int level, CancellationToken cancellationToken = default)
    {
        var current = await store.GetCurrentAsync(cancellationToken);
        if (current is null)
        {
            return [];
        }

        return await memory.GetOrCreateAsync($"timetable:subjects:{current.Id:N}:{program}:{level}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6);
            var classIds = await groups.FindEdupageIdsAsync(program, level, cancellationToken);
            if (classIds.Count == 0)
            {
                return (IReadOnlyList<SubjectInfo>)[];
            }

            var names = await db.SessionClasses.AsNoTracking()
                .Where(c => c.VersionId == current.Id && classIds.Contains(c.ClassEdupageId))
                .Select(c => c.Session.Subject)
                .ToListAsync(cancellationToken);

            // Même clé, orthographes différentes : on garde l'écriture la plus fréquente.
            return (IReadOnlyList<SubjectInfo>)names
                .GroupBy(SubjectKeys.Normalize)
                .Where(g => g.Key.Length > 0)
                .Select(g => new SubjectInfo(g.Key, g.GroupBy(n => n).OrderByDescending(n => n.Count()).ThenBy(n => n.Key, StringComparer.Ordinal).First().Key))
                .OrderBy(s => s.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true))
                .ToList();
        }) ?? [];
    }
}
