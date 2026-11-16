using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Identity.Application;

/// <summary>
/// Crée le premier admin au démarrage si aucun admin n'existe et que Bootstrap__AdminEmail /
/// Bootstrap__AdminPassword sont définis. Sans effet ensuite.
/// </summary>
internal sealed partial class BootstrapAdminSeeder(
    IIdentityDbContext db,
    IPasswordHasher passwords,
    IOptions<BootstrapAdminOptions> options,
    TimeProvider clock,
    ILogger<BootstrapAdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.AdminEmail) || string.IsNullOrWhiteSpace(o.AdminPassword))
        {
            return;
        }

        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, cancellationToken))
        {
            return;
        }

        if (o.AdminPassword.Length < ValidationRules.PasswordMinLength)
        {
            throw new InvalidOperationException($"Bootstrap:AdminPassword doit contenir au moins {ValidationRules.PasswordMinLength} caractères.");
        }

        var email = EmailRules.Normalize(o.AdminEmail);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            LogEmailTaken(email);
            return;
        }

        db.Users.Add(User.CreateBootstrapAdmin(o.AdminFirstName, o.AdminLastName, email, passwords.Hash(o.AdminPassword), clock.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        LogCreated(email);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Compte admin initial créé : {Email}.")]
    private partial void LogCreated(string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin initial non créé : un compte existe déjà avec {Email}.")]
    private partial void LogEmailTaken(string email);
}
