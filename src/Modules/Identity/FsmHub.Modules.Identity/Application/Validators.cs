using FluentValidation;
using FsmHub.Modules.Identity.Domain;

namespace FsmHub.Modules.Identity.Application;

internal static class ValidationRules
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;

    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(100);

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(256).EmailAddress().WithMessage("Adresse e-mail invalide.");

    /// <summary>E-mail de connexion : personnel, jamais l'adresse universitaire.</summary>
    public static IRuleBuilderOptions<T, string> ValidPersonalEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.ValidEmail()
            .Must(email => !EmailRules.IsUniversityEmail(email))
            .WithMessage(EmailRules.PersonalEmailMessage);

    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(PasswordMinLength).WithMessage($"Le mot de passe doit contenir au moins {PasswordMinLength} caractères.")
            .MaximumLength(PasswordMaxLength);
}

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName).ValidName().WithName("Prénom");
        RuleFor(x => x.LastName).ValidName().WithName("Nom");
        RuleFor(x => x.Email).ValidPersonalEmail();
        RuleFor(x => x.Password).ValidPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Les mots de passe ne correspondent pas.");
        RuleFor(x => x.GroupId).NotEmpty().WithMessage("Choisissez votre classe.");
    }
}

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(ValidationRules.PasswordMaxLength);
    }
}

internal sealed class StartUniversityVerificationRequestValidator : AbstractValidator<StartUniversityVerificationRequest>
{
    public StartUniversityVerificationRequestValidator()
    {
        RuleFor(x => x.UniversityEmail)
            .ValidEmail()
            .Must(EmailRules.IsUniversityEmail)
            .WithMessage($"L'adresse doit se terminer par @{EmailRules.UniversityDomain}.");
    }
}

internal sealed class ConfirmUniversityVerificationRequestValidator : AbstractValidator<ConfirmUniversityVerificationRequest>
{
    public ConfirmUniversityVerificationRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches("^[0-9]{6}$").WithMessage("Le code contient 6 chiffres.");
    }
}

internal sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
    }
}

internal sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Code).NotEmpty().Matches("^[0-9]{6}$").WithMessage("Le code contient 6 chiffres.");
        RuleFor(x => x.NewPassword).ValidPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Les mots de passe ne correspondent pas.");
    }
}

internal sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).ValidPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Les mots de passe ne correspondent pas.");
    }
}

internal sealed class InviteUserRequestValidator : AbstractValidator<InviteUserRequest>
{
    public InviteUserRequestValidator()
    {
        RuleFor(x => x.FirstName).ValidName().WithName("Prénom");
        RuleFor(x => x.LastName).ValidName().WithName("Nom");
        RuleFor(x => x.Email).ValidPersonalEmail();
        RuleFor(x => x.Role)
            .Must(r => r is UserRole.Enseignant or UserRole.Admin)
            .WithMessage("Seuls les rôles Enseignant et Admin sont créés sur invitation.");
    }
}

internal sealed class ChangeRoleRequestValidator : AbstractValidator<ChangeRoleRequest>
{
    public ChangeRoleRequestValidator()
    {
        RuleFor(x => x.Role)
            .Must(r => r is UserRole.Etudiant or UserRole.Delegue)
            .WithMessage("Seul le passage Etudiant ↔ Delegue est possible.");
    }
}

internal sealed class ChangeGroupRequestValidator : AbstractValidator<ChangeGroupRequest>
{
    public ChangeGroupRequestValidator()
    {
        RuleFor(x => x.GroupId).NotEmpty();
    }
}

internal sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(ValidationRules.PasswordMaxLength);
        RuleFor(x => x.NewPassword).ValidPassword()
            .NotEqual(x => x.CurrentPassword).WithMessage("Le nouveau mot de passe doit être différent de l'actuel.");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Les mots de passe ne correspondent pas.");
    }
}
