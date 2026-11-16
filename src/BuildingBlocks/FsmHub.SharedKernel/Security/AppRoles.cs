namespace FsmHub.SharedKernel.Security;

/// <summary>Noms des rôles tels qu'ils apparaissent dans le JWT (identiques aux valeurs de l'enum UserRole).</summary>
public static class AppRoles
{
    public const string Etudiant = "Etudiant";
    public const string Delegue = "Delegue";
    public const string Enseignant = "Enseignant";
    public const string Admin = "Admin";
}
