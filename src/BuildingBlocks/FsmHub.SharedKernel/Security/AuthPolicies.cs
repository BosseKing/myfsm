namespace FsmHub.SharedKernel.Security;

/// <summary>
/// Noms des policies d'autorisation. Toutes (sauf <see cref="AllowIncompleteAccount"/>) refusent
/// un compte « incomplet » : classe à rechoisir ou mot de passe à changer.
/// </summary>
public static class AuthPolicies
{
    /// <summary>Policy par défaut et de repli : connecté et compte complet.</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>
    /// Connecté, même si le compte est incomplet : /me, choix de classe, changement de mot de passe, logout.
    /// </summary>
    public const string AllowIncompleteAccount = "AllowIncompleteAccount";

    /// <summary>Compte vérifié (étudiant FSM confirmé, enseignant ou admin).</summary>
    public const string VerifiedUser = "VerifiedUser";

    /// <summary>Délégué vérifié.</summary>
    public const string Delegate = "Delegate";

    public const string TeacherOrAdmin = "TeacherOrAdmin";

    public const string Admin = "Admin";

    /// <summary>Synchronisation des classes : admin (JWT) ou clé d'API "GroupSync".</summary>
    public const string GroupSync = "GroupSync";
}
