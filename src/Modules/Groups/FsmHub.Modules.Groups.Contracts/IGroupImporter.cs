namespace FsmHub.Modules.Groups.Contracts;

public enum GroupSyncSource
{
    /// <summary>Liste envoyée à POST /api/admin/groups/sync.</summary>
    Api,

    /// <summary>Récupération automatique sur fsm.edupage.org.</summary>
    EduPage,
}

public enum GroupSyncTrigger
{
    /// <summary>Tâche planifiée (nuit).</summary>
    Scheduled,

    /// <summary>Déclenchement manuel par un admin.</summary>
    Admin,

    /// <summary>Récupération automatique : aucun emploi du temps en base (démarrage, ou page ouverte par un étudiant).</summary>
    Automatic,

    /// <summary>Service externe authentifié par clé d'API.</summary>
    ApiKey,
}

/// <param name="EdupageId">Identifiant EduPage de la classe (unique dans une année EduPage).</param>
/// <param name="Name">Nom court (ex : LEEA1ATD1TP2).</param>
/// <param name="DisplayName">Nom long, facultatif.</param>
public sealed record GroupImportItem(string EdupageId, string Name, string? DisplayName = null);

/// <summary>Liste COMPLÈTE des classes : celles absentes seront désactivées (sauf garde-fou).</summary>
public sealed record GroupImportCommand(
    IReadOnlyList<GroupImportItem> Items,
    GroupSyncSource Source,
    GroupSyncTrigger Trigger,
    int? EdupageYear = null,
    string? TimetableId = null);

/// <summary>
/// Résultat d'une synchronisation. <c>AcademicYearChanged</c> : une année EduPage plus récente que
/// l'actuelle (<c>PreviousEdupageYear</c>) a été détectée et « nouvelle année universitaire » déclenchée.
/// <c>StudentsFlaggedForReselection</c> : étudiants obligés de rechoisir leur classe suite à cet import.
/// <c>StudentsReassigned</c> / <c>ReassignedGroups</c> : même année, étudiants rattachés automatiquement à
/// la nouvelle classe de même nom (« ancienne → nouvelle »). <c>GroupsWithoutReplacement</c> : classes
/// disparues sans remplaçant, dont les étudiants doivent rechoisir leur classe.
/// <c>Error</c> : raison de l'échec, ou erreur survenue lors de la mise à jour des étudiants.
/// </summary>
public sealed record GroupImportResult(
    Guid RunId,
    bool Succeeded,
    bool GuardTriggered,
    string? Error,
    int Received,
    int ActiveBefore,
    int Created,
    int Updated,
    int Reactivated,
    int Deactivated,
    int Unchanged,
    IReadOnlyList<string> UnparsedNames,
    DateTimeOffset FinishedAt,
    bool AcademicYearChanged = false,
    int? PreviousEdupageYear = null,
    int StudentsFlaggedForReselection = 0,
    int StudentsReassigned = 0,
    IReadOnlyList<string>? ReassignedGroups = null,
    IReadOnlyList<string>? GroupsWithoutReplacement = null);

/// <summary>Import / synchronisation des classes, appelable par les autres modules (sans HTTP).</summary>
public interface IGroupImporter
{
    Task<GroupImportResult> ImportAsync(GroupImportCommand command, CancellationToken cancellationToken = default);

    /// <summary>Enregistre un échec survenu avant l'import (ex : EduPage injoignable). Aucune classe n'est modifiée.</summary>
    Task<GroupImportResult> RecordFailureAsync(
        GroupSyncSource source,
        GroupSyncTrigger trigger,
        string error,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default);
}
