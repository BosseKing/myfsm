namespace FsmHub.Modules.Identity.Domain;

public static class EmailRules
{
    public const string UniversityDomain = "fsm.u-monastir.tn";

    public const string PersonalEmailMessage =
        "Utilisez une adresse e-mail personnelle (Gmail, Outlook…) pour vous connecter. "
        + "L'adresse @" + UniversityDomain + " sert uniquement à vérifier le statut d'étudiant.";

    /// <summary>Forme canonique stockée en base (comparaisons insensibles à la casse).</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    /// <summary>Vrai si l'adresse se termine exactement par @fsm.u-monastir.tn (sous-domaines refusés).</summary>
    public static bool IsUniversityEmail(string email)
    {
        var normalized = Normalize(email);
        var at = normalized.LastIndexOf('@');
        return at > 0
            && normalized.IndexOf('@') == at
            && string.Equals(normalized[(at + 1)..], UniversityDomain, StringComparison.Ordinal);
    }
}
