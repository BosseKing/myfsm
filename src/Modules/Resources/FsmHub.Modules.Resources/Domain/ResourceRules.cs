namespace FsmHub.Modules.Resources.Domain;

public static class ResourceLimits
{
    public const long MaxFileBytes = FileLimits.MaxFileBytes;
    public const int MaxPhotos = 20;
    public const int DailyDeposits = 20;

    /// <summary>Envois de fichiers par jour (un envoi peut être abandonné avant publication).</summary>
    public const int DailyFileUploads = 2 * DailyDeposits;

    public const int HourlyFileUrls = FileLimits.HourlyFileUrls;
    public const int ReportsToHide = ModerationRules.ReportsToHide;
}

public static class ResourceTypes
{
    /// <summary>Examen et Corrigé : année et session obligatoires.</summary>
    public static bool NeedsExamInfo(ResourceType type) => type is ResourceType.Examen or ResourceType.Corrige;
}

public static class DepositPolicy
{
    /// <summary>
    /// Enseignants : partout. Étudiants : leur filière, à leur niveau ou à un niveau inférieur
    /// (un L2 peut partager ses documents de L1).
    /// </summary>
    public static bool CanDeposit(bool isTeacher, string? userProgram, int? userLevel, string program, int level) =>
        isTeacher || (userProgram == program && userLevel is { } own && level >= 1 && level <= own);
}

public static class ModerationPolicy
{
    /// <summary>Admin : tout. Délégué vérifié : toute sa filière et tout son niveau.</summary>
    public static bool CanModerate(bool isAdmin, bool isDelegate, string? delegateProgram, int? delegateLevel, string program, int level) =>
        ModerationRules.CanModerateLevel(isAdmin, isDelegate, delegateProgram, delegateLevel, program, level);
}

public static class UploaderNames
{
    public const string Anonymous = "Anonyme";

    /// <summary>« Yasmine B. » pour un étudiant, nom complet pour un enseignant.</summary>
    public static string Display(string firstName, string lastName, bool teacher) =>
        teacher ? $"{firstName} {lastName}".Trim()
            : string.IsNullOrWhiteSpace(lastName) ? firstName : $"{firstName} {char.ToUpperInvariant(lastName.Trim()[0])}.";
}
