using FluentValidation;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Groups.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Groups.Application;

/// <param name="EdupageId">Identifiant EduPage de la classe.</param>
/// <param name="Name">Nom court (ex : LEEA1ATD1TP2).</param>
/// <param name="DisplayName">Nom long, facultatif.</param>
public sealed record GroupSyncItem(string EdupageId, string Name, string? DisplayName = null);

/// <summary>Liste complète des classes : celles absentes seront désactivées (sauf garde-fou).</summary>
/// <param name="Groups">Classes.</param>
/// <param name="EdupageYear">Année EduPage (ex : 2026) ; facultative.</param>
public sealed record GroupSyncRequest(IReadOnlyList<GroupSyncItem> Groups, int? EdupageYear = null);

/// <summary>Dernière synchronisation, et dernière synchronisation réussie.</summary>
public sealed record GroupSyncStatusResponse(GroupImportResult? LastRun, GroupImportResult? LastSuccessfulRun);

internal sealed class GroupSyncRequestValidator : AbstractValidator<GroupSyncRequest>
{
    public GroupSyncRequestValidator()
    {
        RuleFor(x => x.Groups).NotNull();
        RuleFor(x => x.Groups)
            .Must(groups => groups.Select(g => g.EdupageId?.Trim()).Distinct(StringComparer.Ordinal).Count() == groups.Count)
            .When(x => x.Groups is { Count: > 0 })
            .WithMessage("Chaque edupageId doit être unique.");
        RuleForEach(x => x.Groups).ChildRules(item =>
        {
            item.RuleFor(i => i.EdupageId).NotEmpty().MaximumLength(64);
            item.RuleFor(i => i.Name).NotEmpty().MaximumLength(64);
            item.RuleFor(i => i.DisplayName).MaximumLength(256);
        });
        RuleFor(x => x.EdupageYear).InclusiveBetween(2000, 2100).When(x => x.EdupageYear is not null);
    }
}

/// <summary>
/// Synchronisation des classes. Garde-fou : une liste vide, ou de moins de 50 % du nombre de classes
/// actives, est considérée comme une récupération ratée — RIEN n'est modifié et l'échec est tracé.
/// </summary>
internal sealed partial class GroupImporter(
    IGroupsDbContext db,
    TimeProvider clock,
    IEnumerable<IGroupMembershipHandler> membershipHandlers,
    ILogger<GroupImporter> logger) : IGroupImporter
{
    public const double MinimumRatioOfActiveGroups = 0.5;

    public async Task<GroupImportResult> ImportAsync(GroupImportCommand command, CancellationToken cancellationToken = default)
    {
        var startedAt = clock.GetUtcNow();
        var activeBefore = await db.Groups.CountAsync(g => g.IsActive, cancellationToken);

        if (command.Items.Count == 0 || command.Items.Count < activeBefore * MinimumRatioOfActiveGroups)
        {
            var error = $"Garde-fou : {command.Items.Count} classe(s) reçue(s) pour {activeBefore} classe(s) active(s) "
                + $"(minimum {MinimumRatioOfActiveGroups:P0}). Aucune modification appliquée.";
            LogGuardTriggered(command.Source, command.Items.Count, activeBefore);
            return await SaveRunAsync(
                GroupSyncRun.Failure(command.Source, command.Trigger, error, startedAt, clock.GetUtcNow(),
                    guardTriggered: true, command.Items.Count, activeBefore, command.EdupageYear, command.TimetableId),
                cancellationToken);
        }

        var year = command.EdupageYear;

        // Année EduPage en vigueur avant l'import (la plus récente parmi les classes actives).
        var currentYear = await db.Groups.Where(g => g.IsActive && g.EdupageYear != null).MaxAsync(g => g.EdupageYear, cancellationToken);
        var newAcademicYear = year is { } incoming && currentYear is { } current && incoming > current;

        var existing = await db.Groups.Where(g => g.EdupageYear == year).ToDictionaryAsync(g => g.EdupageId, StringComparer.Ordinal, cancellationToken);
        var now = clock.GetUtcNow();

        int created = 0, updated = 0, reactivated = 0, unchanged = 0, deactivated = 0;
        var createdGroups = new List<StudentGroup>();
        var unparsed = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in command.Items)
        {
            var edupageId = item.EdupageId.Trim();
            if (!seen.Add(edupageId))
            {
                continue; // doublon dans la liste : on garde la première occurrence
            }

            var name = item.Name.Trim();
            var displayName = string.IsNullOrWhiteSpace(item.DisplayName) ? null : item.DisplayName.Trim();

            if (!GroupNameParser.TryParse(name, out var parsed))
            {
                unparsed.Add(name);
                LogUnparsedName(name, edupageId);
            }

            if (existing.TryGetValue(edupageId, out var group))
            {
                switch (group.SyncFrom(name, displayName, parsed, now))
                {
                    case SyncChange.Updated: updated++; break;
                    case SyncChange.Reactivated: reactivated++; break;
                    default: unchanged++; break;
                }
            }
            else
            {
                var newGroup = StudentGroup.Create(year, edupageId, name, displayName, parsed, now);
                db.Groups.Add(newGroup);
                createdGroups.Add(newGroup);
                created++;
            }
        }

        // Jamais de suppression : les classes peuvent être liées à des étudiants.
        // Toute classe active absente de la liste (même d'une autre année EduPage) est désactivée.
        var toDeactivate = await db.Groups
            .Where(g => g.IsActive && g.EdupageYear != year) // sémantique C# : null != 2026 est vrai
            .ToListAsync(cancellationToken);
        toDeactivate.AddRange(existing.Values.Where(g => !seen.Contains(g.EdupageId)));
        var justDeactivated = new HashSet<StudentGroup>();
        foreach (var group in toDeactivate.Distinct())
        {
            if (group.Deactivate(now))
            {
                deactivated++;
                justDeactivated.Add(group);
            }
        }

        // Même année (ex : S1 → S2) : classes disparues → remplaçante de même nom normalisé ?
        var matches = GroupReplacementMatcher.Match(
            existing.Values.Where(justDeactivated.Contains),
            existing.Values.Concat(createdGroups));

        // 1. Les classes d'abord : les étudiants pourront ensuite être rattachés aux nouvelles classes.
        await db.SaveChangesAsync(cancellationToken);
        LogSyncCompleted(command.Source, created, updated, reactivated, deactivated);

        var run = GroupSyncRun.Success(command, startedAt, clock.GetUtcNow(), activeBefore, created, updated, reactivated, deactivated, unchanged, unparsed);

        // 2. Les étudiants (module Identity, via le contrat IGroupMembershipHandler).
        //    On n'arrive ici que si le garde-fou des 50 % est passé.
        try
        {
            if (newAcademicYear)
            {
                var flagged = 0;
                foreach (var handler in membershipHandlers)
                {
                    flagged += await handler.StartNewAcademicYearAsync(currentYear!.Value, year!.Value, cancellationToken);
                }

                run.RecordAcademicYearChange(currentYear!.Value, flagged);
                LogNewAcademicYear(currentYear.Value, year!.Value, flagged);
            }
            else if (matches.Count > 0)
            {
                await ApplySameYearChangesAsync(run, matches, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogMembershipFailed(ex);
            run.RecordMembershipError(ex.Message);
        }

        return await SaveRunAsync(run, cancellationToken);
    }

    private async Task ApplySameYearChangesAsync(GroupSyncRun run, IReadOnlyList<GroupReplacementMatch> matches, CancellationToken cancellationToken)
    {
        var replacements = matches
            .Where(m => m.Replacement is not null)
            .Select(m => new GroupReplacement(m.Removed.Id, m.Removed.FullName, m.Replacement!.Id, m.Replacement.FullName))
            .ToList();
        var removed = matches
            .Where(m => m.Replacement is null)
            .Select(m => new RemovedGroup(m.Removed.Id, m.Removed.FullName))
            .ToList();

        foreach (var r in replacements)
        {
            LogReplacementFound(r.OldName, r.OldGroupId, r.NewName, r.NewGroupId);
        }

        foreach (var r in removed)
        {
            LogNoReplacement(r.Name, r.GroupId);
        }

        int reassigned = 0, flagged = 0;
        foreach (var handler in membershipHandlers)
        {
            var outcome = await handler.ApplyGroupChangesAsync(replacements, removed, cancellationToken);
            reassigned += outcome.StudentsReassigned;
            flagged += outcome.StudentsFlaggedForReselection;
        }

        run.RecordGroupChanges(
            replacements.Select(r => $"{r.OldName} ({r.OldGroupId}) → {r.NewName} ({r.NewGroupId})"),
            removed.Select(r => $"{r.Name} ({r.GroupId})"),
            reassigned,
            flagged);
    }

    public async Task<GroupImportResult> RecordFailureAsync(
        GroupSyncSource source, GroupSyncTrigger trigger, string error, DateTimeOffset startedAt, CancellationToken cancellationToken = default)
    {
        LogSyncFailed(source, error);
        return await SaveRunAsync(GroupSyncRun.Failure(source, trigger, error, startedAt, clock.GetUtcNow()), cancellationToken);
    }

    public async Task<GroupSyncStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var last = await db.SyncRuns.AsNoTracking().OrderByDescending(r => r.FinishedAt).FirstOrDefaultAsync(cancellationToken);
        var lastSuccess = last is { Succeeded: true }
            ? last
            : await db.SyncRuns.AsNoTracking().Where(r => r.Succeeded).OrderByDescending(r => r.FinishedAt).FirstOrDefaultAsync(cancellationToken);
        return new GroupSyncStatusResponse(last?.ToResult(), lastSuccess?.ToResult());
    }

    public async Task<IReadOnlyList<GroupImportResult>> GetRecentRunsAsync(int limit, CancellationToken cancellationToken)
    {
        var runs = await db.SyncRuns.AsNoTracking()
            .OrderByDescending(r => r.FinishedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);
        return runs.Select(r => r.ToResult()).ToList();
    }

    private async Task<GroupImportResult> SaveRunAsync(GroupSyncRun run, CancellationToken cancellationToken)
    {
        db.SyncRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        return run.ToResult();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Nom de classe hors format, stocké sans découpage : {Name} (EduPage {EdupageId}).")]
    private partial void LogUnparsedName(string name, string edupageId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Synchronisation des classes ({Source}) : {Created} créées, {Updated} modifiées, {Reactivated} réactivées, {Deactivated} désactivées.")]
    private partial void LogSyncCompleted(GroupSyncSource source, int created, int updated, int reactivated, int deactivated);

    [LoggerMessage(Level = LogLevel.Error, Message = "Synchronisation des classes ({Source}) bloquée par le garde-fou : {Received} classe(s) reçue(s) pour {ActiveBefore} active(s). État précédent conservé.")]
    private partial void LogGuardTriggered(GroupSyncSource source, int received, int activeBefore);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NOUVELLE ANNÉE UNIVERSITAIRE EduPage détectée ({PreviousYear} → {NewYear}) : « nouvelle année » déclenchée automatiquement, {Students} étudiant(s) doivent rechoisir leur classe.")]
    private partial void LogNewAcademicYear(int previousYear, int newYear, int students);

    [LoggerMessage(Level = LogLevel.Information, Message = "Classe {OldName} ({OldId}) disparue d'EduPage, remplacée par {NewName} ({NewId}) : ses étudiants y sont rattachés.")]
    private partial void LogReplacementFound(string oldName, Guid oldId, string newName, Guid newId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Classe {Name} ({Id}) disparue d'EduPage sans remplaçante unique : ses étudiants devront rechoisir leur classe.")]
    private partial void LogNoReplacement(string name, Guid id);

    [LoggerMessage(Level = LogLevel.Error, Message = "Classes synchronisées, mais la mise à jour des étudiants a échoué.")]
    private partial void LogMembershipFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Synchronisation des classes ({Source}) en échec : {Error}. État précédent conservé.")]
    private partial void LogSyncFailed(GroupSyncSource source, string error);
}
