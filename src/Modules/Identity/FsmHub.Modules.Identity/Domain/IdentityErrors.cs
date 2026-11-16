using FsmHub.SharedKernel.Results;

namespace FsmHub.Modules.Identity.Domain;

/// <summary>Erreurs du module. Les codes (snake_case) sont stables : le frontend peut s'y fier.</summary>
public static class IdentityErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("invalid_credentials", "E-mail ou mot de passe incorrect.");

    public static readonly Error AccountSuspended =
        Error.Forbidden("account_suspended", "Ce compte est suspendu.");

    public static Error TooManyLoginAttempts(TimeSpan retryAfter) =>
        Error.TooManyRequests("too_many_login_attempts", "Trop de tentatives de connexion. Réessayez plus tard.", retryAfter);

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("invalid_refresh_token", "Session expirée ou invalide. Veuillez vous reconnecter.");

    public static readonly Error EmailTaken =
        Error.Conflict("email_taken", "Un compte existe déjà avec cette adresse e-mail.");

    public static readonly Error UniversityEmailAsPersonalEmail =
        Error.Validation("university_email_not_allowed", EmailRules.PersonalEmailMessage);

    public static readonly Error InvalidCurrentPassword =
        Error.Validation("invalid_current_password", "Mot de passe actuel incorrect.");

    public static readonly Error InvalidGroup =
        Error.Validation("invalid_group", "Cette classe n'existe pas, n'est plus active ou n'est pas une classe d'étudiants.");

    public static readonly Error UserNotFound =
        Error.NotFound("user_not_found", "Utilisateur introuvable.");

    public static readonly Error StudentNotFound =
        Error.NotFound("student_not_found", "Étudiant introuvable dans votre classe.");

    public static readonly Error AlreadyVerified =
        Error.Conflict("already_verified", "Ce compte est déjà vérifié.");

    public static readonly Error UniversityEmailTaken =
        Error.Conflict("university_email_taken", "Cette adresse universitaire a déjà servi à vérifier un autre compte.");

    public static readonly Error NoPendingCode =
        Error.Validation("no_pending_code", "Aucun code en cours. Demandez un nouveau code.");

    public static Error InvalidCode(int remainingAttempts) =>
        Error.Validation("invalid_code", "Code incorrect.").With("remainingAttempts", remainingAttempts);

    public static readonly Error CodeExpired =
        Error.Validation("code_expired", "Ce code a expiré. Demandez un nouveau code.");

    public static readonly Error CodeAttemptsExceeded =
        Error.Validation("code_attempts_exceeded", "Nombre maximal d'essais atteint. Demandez un nouveau code.");

    public static Error CodeResendTooSoon(TimeSpan retryAfter) =>
        Error.TooManyRequests("code_resend_too_soon", "Veuillez patienter avant de demander un nouveau code.", retryAfter);

    /// <summary>Volontairement générique (ne révèle pas si le compte existe).</summary>
    public static readonly Error InvalidOrExpiredResetCode =
        Error.Validation("invalid_or_expired_code", "Code invalide ou expiré.");

    public static readonly Error InvalidInvitation =
        Error.Validation("invalid_invitation", "Lien d'invitation invalide ou expiré.");

    public static readonly Error InvitationAlreadyAccepted =
        Error.Conflict("invitation_already_accepted", "Ce compte a déjà été activé.");

    public static Error GroupChangeTooSoon(DateTimeOffset nextAllowedAt) =>
        Error.Conflict("group_change_too_soon", "Vous avez déjà changé de classe il y a moins de 30 jours.")
            .With("nextAllowedAt", nextAllowedAt);

    public static readonly Error GroupNotApplicable =
        Error.Forbidden("group_not_applicable", "Seuls les étudiants appartiennent à une classe.");

    public static readonly Error RoleChangeNotAllowed =
        Error.Validation("role_change_not_allowed", "Seul le passage Etudiant ↔ Delegue est possible.");

    public static readonly Error NotAStudent =
        Error.Validation("not_a_student", "Cet utilisateur n'est pas un étudiant.");

    public static readonly Error CannotSuspendSelf =
        Error.Validation("cannot_suspend_self", "Vous ne pouvez pas suspendre votre propre compte.");
}
