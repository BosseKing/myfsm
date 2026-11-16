namespace FsmHub.Modules.Identity.Domain;

/// <summary>Les noms sont identiques à <see cref="FsmHub.SharedKernel.Security.AppRoles"/>.</summary>
public enum UserRole
{
    Etudiant,
    Delegue,
    Enseignant,
    Admin,
}

public enum UserStatus
{
    /// <summary>Compte créé par un admin, mot de passe pas encore choisi.</summary>
    PendingInvitation,
    Active,
    Suspended,
}

public enum VerificationMethod
{
    /// <summary>Code reçu sur l'adresse @fsm.u-monastir.tn.</summary>
    UniversityEmail,

    /// <summary>Validé manuellement par un délégué de la même classe.</summary>
    Delegate,

    /// <summary>Validé manuellement par un admin.</summary>
    Admin,

    /// <summary>Enseignant / admin créé sur invitation.</summary>
    Invitation,
}

public enum TokenPurpose
{
    UniversityEmailVerification,
    PasswordReset,
    Invitation,
}
