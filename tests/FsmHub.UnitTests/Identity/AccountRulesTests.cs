using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;

namespace FsmHub.UnitTests.Identity;

public sealed class AccountRulesTests
{
    private static readonly DateTimeOffset Registered = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Delegate_who_changes_group_becomes_a_student_again()
    {
        var user = User.RegisterStudent("Amira", "Ben Salah", "amira@example.com", "hash", Guid.NewGuid(), Registered);
        Assert.True(user.ChangeRole(UserRole.Delegue, Registered).IsSuccess);

        Assert.True(user.ChangeGroup(Guid.NewGuid(), Registered.AddHours(1)).IsSuccess);

        Assert.Equal(UserRole.Etudiant, user.Role);
    }

    [Fact]
    public void Delegate_who_confirms_the_same_group_stays_delegate()
    {
        var group = Guid.NewGuid();
        var user = User.RegisterStudent("Amira", "Ben Salah", "amira@example.com", "hash", group, Registered);
        user.ChangeRole(UserRole.Delegue, Registered);
        user.RequireGroupReselectionForTests();

        Assert.True(user.ChangeGroup(group, Registered.AddDays(40)).IsSuccess);

        Assert.Equal(UserRole.Delegue, user.Role);
    }

    [Fact]
    public void Delegate_whose_change_is_refused_stays_delegate()
    {
        var user = User.RegisterStudent("Amira", "Ben Salah", "amira@example.com", "hash", Guid.NewGuid(), Registered);
        user.ChangeRole(UserRole.Delegue, Registered);
        user.ChangeGroup(Guid.NewGuid(), Registered.AddDays(2)); // repasse étudiant
        user.ChangeRole(UserRole.Delegue, Registered.AddDays(3));

        Assert.False(user.ChangeGroup(Guid.NewGuid(), Registered.AddDays(4)).IsSuccess); // < 30 jours

        Assert.Equal(UserRole.Delegue, user.Role);
    }

    [Fact]
    public void Bootstrap_admin_must_change_password_until_a_new_one_is_set()
    {
        var admin = User.CreateBootstrapAdmin("Admin", "FSM", "admin@example.com", "hash", Registered);
        Assert.True(admin.MustChangePassword);

        admin.RehashPassword("rehash");
        Assert.True(admin.MustChangePassword);

        admin.SetNewPassword("new-hash", Registered.AddMinutes(1));
        Assert.False(admin.MustChangePassword);
    }

    [Theory]
    [InlineData("sami.trabelsi@fsm.u-monastir.tn")]
    [InlineData("SAMI@FSM.U-MONASTIR.TN")]
    public void University_address_is_refused_as_personal_email_at_registration(string email)
    {
        var result = new RegisterRequestValidator().Validate(
            new RegisterRequest("Sami", "Trabelsi", email, "MotDePasse-123", "MotDePasse-123", Guid.NewGuid()));

        var error = Assert.Single(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Email));
        Assert.Equal(EmailRules.PersonalEmailMessage, error.ErrorMessage);
    }

    [Fact]
    public void University_address_is_refused_when_an_admin_creates_an_account()
    {
        var result = new InviteUserRequestValidator().Validate(
            new InviteUserRequest("Prof", "X", "prof@fsm.u-monastir.tn", UserRole.Enseignant));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(InviteUserRequest.Email) && e.ErrorMessage == EmailRules.PersonalEmailMessage);
    }

    [Fact]
    public void Personal_address_is_accepted()
    {
        var result = new RegisterRequestValidator().Validate(
            new RegisterRequest("Sami", "Trabelsi", "sami@gmail.com", "MotDePasse-123", "MotDePasse-123", Guid.NewGuid()));

        Assert.True(result.IsValid);
    }
}
