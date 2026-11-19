namespace FsmHub.SharedKernel.Moderation;

/// <summary>Motifs de signalement, communs aux ressources, annonces et commentaires.</summary>
public enum ReportReason
{
    HorsSujet,
    Doublon,
    Illisible,
    ContenuProtege,
    Inapproprie,
}

public enum ModerationActionType
{
    MasquageAutomatique,
    Retrait,
    Restauration,

    /// <summary>Commentaire supprimé par l'auteur de l'annonce.</summary>
    SuppressionParAuteur,
}

public static class ModerationRules
{
    /// <summary>Signalements de comptes différents qui masquent automatiquement un contenu (ressource, commentaire).</summary>
    public const int ReportsToHide = 3;

    /// <summary>Admin : tout. Délégué vérifié : toute sa filière et tout son niveau.</summary>
    public static bool CanModerateLevel(bool isAdmin, bool isDelegate, string? delegateProgram, int? delegateLevel, string? program, int? level) =>
        isAdmin || (isDelegate && delegateProgram is not null && delegateProgram == program && delegateLevel == level);
}
