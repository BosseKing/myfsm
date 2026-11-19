using FsmHub.Modules.Identity.Domain;

namespace FsmHub.Modules.Identity.Application;

// ---------- Requêtes ----------

public sealed record RegisterRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    string ConfirmPassword,
    Guid GroupId);

public sealed record LoginRequest(string Email, string Password);

public sealed record StartUniversityVerificationRequest(string UniversityEmail);

public sealed record ConfirmUniversityVerificationRequest(string Code);

/// <summary>E-mail personnel ou adresse universitaire vérifiée.</summary>
public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword, string ConfirmPassword);

public sealed record AcceptInvitationRequest(string Token, string Password, string ConfirmPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);

public sealed record InviteUserRequest(string FirstName, string LastName, string Email, UserRole Role);

public sealed record ChangeRoleRequest(UserRole Role);

public sealed record ChangeGroupRequest(Guid GroupId);

// ---------- Réponses ----------

/// <summary>Réponse de connexion. Le refresh token est envoyé dans un cookie HttpOnly, pas dans le corps.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, CurrentUserResponse User);

public sealed record UserGroupResponse(Guid Id, string FullName);

public sealed record CurrentUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    UserRole Role,
    UserStatus Status,
    bool IsVerified,
    VerificationMethod? VerificationMethod,
    string? UniversityEmail,
    UserGroupResponse? Group,
    bool MustReselectGroup,
    bool CanChangeGroup,
    DateTimeOffset? NextGroupChangeAllowedAt,
    bool MustChangePassword,
    bool HideFromSearch = false);

/// <summary>« Ne pas apparaître dans les recherches ».</summary>
public sealed record SearchVisibilityRequest(bool Hidden);

public sealed record VerificationCodeSentResponse(DateTimeOffset ExpiresAt, DateTimeOffset ResendAvailableAt);

/// <summary>Étudiant vu par un délégué (pas d'e-mail exposé).</summary>
public sealed record ClassmateResponse(
    Guid Id,
    string FirstName,
    string LastName,
    UserRole Role,
    bool IsVerified,
    VerificationMethod? VerificationMethod,
    DateTimeOffset CreatedAt);

public sealed record AdminUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    UserRole Role,
    UserStatus Status,
    bool IsVerified,
    VerificationMethod? VerificationMethod,
    Guid? VerifiedByUserId,
    string? UniversityEmail,
    UserGroupResponse? Group,
    bool MustReselectGroup,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record AdminUserPageResponse(IReadOnlyList<AdminUserResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record AcademicYearResetResponse(int AffectedStudents);
