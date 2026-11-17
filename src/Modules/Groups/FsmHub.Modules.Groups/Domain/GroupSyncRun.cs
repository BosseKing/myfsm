using FsmHub.Modules.Groups.Contracts;

namespace FsmHub.Modules.Groups.Domain;

/// <summary>Trace d'une synchronisation des classes (réussie ou non), consultable par l'admin.</summary>
public sealed class GroupSyncRun
{
    private GroupSyncRun()
    {
    }

    public Guid Id { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset FinishedAt { get; private set; }
    public GroupSyncSource Source { get; private set; }
    public GroupSyncTrigger Trigger { get; private set; }
    public bool Succeeded { get; private set; }

    /// <summary>Vrai si le garde-fou anti-désactivation massive a bloqué l'import.</summary>
    public bool GuardTriggered { get; private set; }

    public string? Error { get; private set; }
    public int? EdupageYear { get; private set; }
    public string? TimetableId { get; private set; }

    public int Received { get; private set; }
    public int ActiveBefore { get; private set; }
    public int Created { get; private set; }
    public int Updated { get; private set; }
    public int Reactivated { get; private set; }
    public int Deactivated { get; private set; }
    public int Unchanged { get; private set; }
    public List<string> UnparsedNames { get; private set; } = [];

    /// <summary>Année EduPage plus récente détectée : « nouvelle année universitaire » déclenchée.</summary>
    public bool AcademicYearChanged { get; private set; }

    public int? PreviousEdupageYear { get; private set; }

    /// <summary>Étudiants obligés de rechoisir leur classe suite à cet import.</summary>
    public int StudentsFlaggedForReselection { get; private set; }

    /// <summary>Même année : étudiants rattachés automatiquement à la nouvelle classe de même nom.</summary>
    public int StudentsReassigned { get; private set; }

    /// <summary>« ANCIEN (id) → NOUVEAU (id) ».</summary>
    public List<string> ReassignedGroups { get; private set; } = [];

    /// <summary>Classes disparues sans remplaçant (leurs étudiants doivent rechoisir).</summary>
    public List<string> GroupsWithoutReplacement { get; private set; } = [];

    public void RecordGroupChanges(IEnumerable<string> reassigned, IEnumerable<string> withoutReplacement, int studentsReassigned, int studentsFlagged)
    {
        ReassignedGroups = reassigned.ToList();
        GroupsWithoutReplacement = withoutReplacement.ToList();
        StudentsReassigned = studentsReassigned;
        StudentsFlaggedForReselection += studentsFlagged;
    }

    public void RecordAcademicYearChange(int previousYear, int studentsFlagged)
    {
        AcademicYearChanged = true;
        PreviousEdupageYear = previousYear;
        StudentsFlaggedForReselection += studentsFlagged;
    }

    /// <summary>Les classes sont à jour mais la mise à jour des étudiants a échoué.</summary>
    public void RecordMembershipError(string error)
    {
        var message = $"Mise à jour des étudiants en échec : {error}";
        Error = message.Length > 2000 ? message[..2000] : message;
    }

    public static GroupSyncRun Success(
        GroupImportCommand command, DateTimeOffset startedAt, DateTimeOffset finishedAt, int activeBefore,
        int created, int updated, int reactivated, int deactivated, int unchanged, List<string> unparsed) =>
        new()
        {
            Id = Guid.CreateVersion7(finishedAt),
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            Source = command.Source,
            Trigger = command.Trigger,
            Succeeded = true,
            EdupageYear = command.EdupageYear,
            TimetableId = command.TimetableId,
            Received = command.Items.Count,
            ActiveBefore = activeBefore,
            Created = created,
            Updated = updated,
            Reactivated = reactivated,
            Deactivated = deactivated,
            Unchanged = unchanged,
            UnparsedNames = unparsed,
        };

    public static GroupSyncRun Failure(
        GroupSyncSource source, GroupSyncTrigger trigger, string error, DateTimeOffset startedAt, DateTimeOffset finishedAt,
        bool guardTriggered = false, int received = 0, int activeBefore = 0, int? edupageYear = null, string? timetableId = null) =>
        new()
        {
            Id = Guid.CreateVersion7(finishedAt),
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            Source = source,
            Trigger = trigger,
            Succeeded = false,
            GuardTriggered = guardTriggered,
            Error = error.Length > 2000 ? error[..2000] : error,
            EdupageYear = edupageYear,
            TimetableId = timetableId,
            Received = received,
            ActiveBefore = activeBefore,
        };

    public GroupImportResult ToResult() =>
        new(Id, Succeeded, GuardTriggered, Error, Received, ActiveBefore, Created, Updated, Reactivated, Deactivated, Unchanged,
            UnparsedNames, FinishedAt, AcademicYearChanged, PreviousEdupageYear, StudentsFlaggedForReselection,
            StudentsReassigned, ReassignedGroups, GroupsWithoutReplacement);
}
