using FsmHub.SharedKernel.Results;

namespace FsmHub.Modules.Identity.Domain;

public sealed class User
{
    private User()
    {
    }

    public Guid Id { get; private set; }
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;

    /// <summary>E-mail personnel (identifiant de connexion), normalisé en minuscules.</summary>
    public string Email { get; private set; } = null!;

    /// <summary>Null tant qu'une invitation n'a pas été acceptée.</summary>
    public string? PasswordHash { get; private set; }

    public UserRole Role { get; private set; }
    public UserStatus Status { get; private set; }

    /// <summary>Adresse @fsm.u-monastir.tn, renseignée uniquement après vérification (unique).</summary>
    public string? UniversityEmail { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }
    public VerificationMethod? VerificationMethod { get; private set; }
    public Guid? VerifiedByUserId { get; private set; }

    /// <summary>Classe EduPage (étudiants et délégués uniquement).</summary>
    public Guid? GroupId { get; private set; }
    public DateTimeOffset? GroupChangedAt { get; private set; }
    public bool MustReselectGroup { get; private set; }

    /// <summary>Doit choisir un nouveau mot de passe avant d'accéder à l'application (admin initial).</summary>
    public bool MustChangePassword { get; private set; }

    /// <summary>« Ne pas apparaître dans les recherches » (invitations dans les groupes).</summary>
    public bool HideFromSearch { get; private set; }

    public void SetHideFromSearch(bool hidden, DateTimeOffset now)
    {
        HideFromSearch = hidden;
        UpdatedAt = now;
    }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    public bool IsVerified => VerifiedAt is not null;
    public bool IsStudent => Role is UserRole.Etudiant or UserRole.Delegue;

    public static User RegisterStudent(
        string firstName, string lastName, string email, string passwordHash, Guid groupId, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = EmailRules.Normalize(email),
            PasswordHash = passwordHash,
            Role = UserRole.Etudiant,
            Status = UserStatus.Active,
            GroupId = groupId,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>Enseignant ou admin créé par un admin ; le mot de passe sera choisi via l'invitation.</summary>
    public static User CreateInvited(string firstName, string lastName, string email, UserRole role, DateTimeOffset now)
    {
        if (role is not (UserRole.Enseignant or UserRole.Admin))
        {
            throw new ArgumentException("Seuls les enseignants et admins sont créés sur invitation.", nameof(role));
        }

        return new User
        {
            Id = Guid.CreateVersion7(now),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = EmailRules.Normalize(email),
            Role = role,
            Status = UserStatus.PendingInvitation,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Premier admin, créé au démarrage à partir de la configuration. Son mot de passe venant d'une
    /// variable d'environnement, il doit le changer à la première connexion.
    /// </summary>
    public static User CreateBootstrapAdmin(string firstName, string lastName, string email, string passwordHash, DateTimeOffset now) =>
        new()
        {
            MustChangePassword = true,
            Id = Guid.CreateVersion7(now),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = EmailRules.Normalize(email),
            PasswordHash = passwordHash,
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            VerifiedAt = now,
            VerificationMethod = Domain.VerificationMethod.Invitation,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public Result AcceptInvitation(string passwordHash, DateTimeOffset now)
    {
        if (Status != UserStatus.PendingInvitation)
        {
            return IdentityErrors.InvitationAlreadyAccepted;
        }

        PasswordHash = passwordHash;
        Status = UserStatus.Active;
        VerifiedAt = now;
        VerificationMethod = Domain.VerificationMethod.Invitation;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Nouveau mot de passe choisi par l'utilisateur (changement ou réinitialisation).</summary>
    public void SetNewPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        MustChangePassword = false;
        UpdatedAt = now;
    }

    /// <summary>Même mot de passe, hashé avec des paramètres plus récents.</summary>
    public void RehashPassword(string passwordHash) => PasswordHash = passwordHash;

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;

    public Result VerifyWithUniversityEmail(string universityEmail, DateTimeOffset now)
    {
        if (IsVerified)
        {
            return IdentityErrors.AlreadyVerified;
        }

        UniversityEmail = EmailRules.Normalize(universityEmail);
        VerifiedAt = now;
        VerificationMethod = Domain.VerificationMethod.UniversityEmail;
        VerifiedByUserId = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Validation manuelle par un délégué ou un admin (solution de secours).</summary>
    public Result VerifyManually(VerificationMethod method, Guid verifiedBy, DateTimeOffset now)
    {
        if (method is not (Domain.VerificationMethod.Delegate or Domain.VerificationMethod.Admin))
        {
            throw new ArgumentException("Méthode de validation manuelle invalide.", nameof(method));
        }

        if (!IsStudent)
        {
            return IdentityErrors.NotAStudent;
        }

        if (IsVerified)
        {
            return IdentityErrors.AlreadyVerified;
        }

        VerifiedAt = now;
        VerificationMethod = method;
        VerifiedByUserId = verifiedBy;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Retrait de la vérification par l'administration (validation faite par erreur) : le compte repasse en accès limité.
    /// Un délégué redevient étudiant (seul un compte vérifié peut être délégué). L'adresse universitaire est libérée.
    /// Sans effet sur un compte déjà non vérifié.
    /// </summary>
    public Result RevokeVerification(DateTimeOffset now)
    {
        if (!IsStudent)
        {
            return IdentityErrors.NotAStudent;
        }

        if (!IsVerified)
        {
            return Result.Success();
        }

        VerifiedAt = null;
        VerificationMethod = null;
        VerifiedByUserId = null;
        UniversityEmail = null;
        Role = UserRole.Etudiant;
        UpdatedAt = now;
        return Result.Success();
    }

    public GroupChangeDecision EvaluateGroupChange(DateTimeOffset now) =>
        GroupChangePolicy.Evaluate(CreatedAt, GroupChangedAt, MustReselectGroup, now);

    public Result ChangeGroup(Guid groupId, DateTimeOffset now)
    {
        if (!IsStudent)
        {
            return IdentityErrors.GroupNotApplicable;
        }

        // Reconfirmer la même classe ne consomme pas le changement mensuel.
        if (GroupId == groupId)
        {
            if (MustReselectGroup)
            {
                MustReselectGroup = false;
                UpdatedAt = now;
            }

            return Result.Success();
        }

        var decision = EvaluateGroupChange(now);
        if (!decision.IsAllowed)
        {
            return IdentityErrors.GroupChangeTooSoon(decision.NextAllowedAt!.Value);
        }

        GroupId = groupId;
        GroupChangedAt = now;
        MustReselectGroup = false;
        UpdatedAt = now;

        // Un délégué l'est pour SA classe : en changer le fait repasser étudiant
        // (l'admin pourra le renommer délégué de sa nouvelle classe).
        if (Role == UserRole.Delegue)
        {
            Role = UserRole.Etudiant;
        }

        return Result.Success();
    }

    public Result ChangeRole(UserRole role, DateTimeOffset now)
    {
        if (!IsStudent || role is not (UserRole.Etudiant or UserRole.Delegue))
        {
            return IdentityErrors.RoleChangeNotAllowed;
        }

        Role = role;
        UpdatedAt = now;
        return Result.Success();
    }

    public void Suspend(DateTimeOffset now)
    {
        Status = UserStatus.Suspended;
        UpdatedAt = now;
    }

    /// <summary>Un compte suspendu sans mot de passe retourne en attente d'invitation.</summary>
    public void Reactivate(DateTimeOffset now)
    {
        if (Status != UserStatus.Suspended)
        {
            return;
        }

        Status = PasswordHash is null ? UserStatus.PendingInvitation : UserStatus.Active;
        UpdatedAt = now;
    }
}
