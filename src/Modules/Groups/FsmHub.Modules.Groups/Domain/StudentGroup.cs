namespace FsmHub.Modules.Groups.Domain;

/// <summary>
/// Classe EduPage (ex : LEEA1TD2TP3). Jamais supprimée : désactivée quand elle disparaît d'EduPage.
/// Clé de synchronisation : (année EduPage, identifiant EduPage) — EduPage recrée tous ses
/// identifiants à chaque nouvelle année universitaire, un même identifiant peut donc être réutilisé.
/// </summary>
public sealed class StudentGroup
{
    private StudentGroup()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Année EduPage (ex : 2026 pour 2026-2027) ; null pour un import manuel sans année.</summary>
    public int? EdupageYear { get; private set; }

    /// <summary>Identifiant côté EduPage (ex : "-950"), utilisé aussi par les cours et créneaux.</summary>
    public string EdupageId { get; private set; } = null!;

    /// <summary>Nom court tel que fourni par EduPage (ex : LEEA1ATD1TP2).</summary>
    public string FullName { get; private set; } = null!;

    /// <summary>Nom long EduPage (ex : « 1ère Année Mastère Professionnel … »), si disponible.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>Filière (ex : LEEA) ; null si le nom ne respecte pas le format.</summary>
    public string? Program { get; private set; }

    public int? Level { get; private set; }

    /// <summary>Section (A, B, C…) quand une promotion est découpée, sinon null.</summary>
    public string? Section { get; private set; }

    public int? Td { get; private set; }
    public int? Tp { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DeactivatedAt { get; private set; }
    public DateTimeOffset LastSyncedAt { get; private set; }

    public bool IsParsed => Program is not null;

    public static StudentGroup Create(
        int? edupageYear, string edupageId, string fullName, string? displayName, ParsedGroupName? parsed, DateTimeOffset now)
    {
        var group = new StudentGroup
        {
            Id = Guid.CreateVersion7(now),
            EdupageYear = edupageYear,
            EdupageId = edupageId,
            IsActive = true,
            CreatedAt = now,
        };
        group.Apply(fullName, displayName, parsed, now);
        return group;
    }

    /// <summary>Met à jour à partir d'un import et indique ce qui a changé.</summary>
    public SyncChange SyncFrom(string fullName, string? displayName, ParsedGroupName? parsed, DateTimeOffset now)
    {
        var wasInactive = !IsActive;
        var changed = FullName != fullName
            || (displayName is not null && DisplayName != displayName)
            || Program != parsed?.Program || Level != parsed?.Level || Section != parsed?.Section
            || Td != parsed?.Td || Tp != parsed?.Tp;

        LastSyncedAt = now;
        if (wasInactive)
        {
            IsActive = true;
            DeactivatedAt = null;
            UpdatedAt = now;
        }

        if (changed)
        {
            Apply(fullName, displayName ?? DisplayName, parsed, now);
        }

        return wasInactive ? SyncChange.Reactivated : changed ? SyncChange.Updated : SyncChange.Unchanged;
    }

    public bool Deactivate(DateTimeOffset now)
    {
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        DeactivatedAt = now;
        UpdatedAt = now;
        return true;
    }

    private void Apply(string fullName, string? displayName, ParsedGroupName? parsed, DateTimeOffset now)
    {
        FullName = fullName;
        DisplayName = displayName;
        Program = parsed?.Program;
        Level = parsed?.Level;
        Section = parsed?.Section;
        Td = parsed?.Td;
        Tp = parsed?.Tp;
        UpdatedAt = now;
        LastSyncedAt = now;
    }
}

public enum SyncChange
{
    Unchanged,
    Updated,
    Reactivated,
}
