using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FsmHub.Modules.Identity.Infrastructure.Persistence;

/// <summary>
/// Projection minimale de groups.student_groups, utilisée uniquement pour déclarer la clé étrangère
/// users.group_id. La table appartient au module Groups : exclue des migrations d'Identity.
/// </summary>
internal sealed class GroupReference
{
    public Guid Id { get; private set; }
}

internal sealed class GroupReferenceConfiguration : IEntityTypeConfiguration<GroupReference>
{
    public void Configure(EntityTypeBuilder<GroupReference> builder)
    {
        builder.ToTable("student_groups", "groups", t => t.ExcludeFromMigrations());
        builder.HasKey(g => g.Id);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(u => u.LastName).HasMaxLength(100).IsRequired();
        builder.Property(u => u.MustChangePassword).HasDefaultValue(false);
        builder.Property(u => u.HideFromSearch).HasDefaultValue(false);

        builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
        builder.HasIndex(u => u.Email).IsUnique();

        // Une adresse universitaire ne peut vérifier qu'un seul compte.
        builder.Property(u => u.UniversityEmail).HasMaxLength(256);
        builder.HasIndex(u => u.UniversityEmail).IsUnique().HasFilter("university_email IS NOT NULL");

        builder.Property(u => u.PasswordHash).HasMaxLength(512);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(16);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(u => u.VerificationMethod).HasConversion<string>().HasMaxLength(24);

        builder.HasOne<User>().WithMany().HasForeignKey(u => u.VerifiedByUserId).OnDelete(DeleteBehavior.Restrict);

        // Une classe liée à des étudiants ne peut pas être supprimée.
        builder.HasOne<GroupReference>().WithMany().HasForeignKey(u => u.GroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(u => u.GroupId);
        builder.HasIndex(u => new { u.Role, u.Status });

        builder.Ignore(u => u.IsVerified);
        builder.Ignore(u => u.IsStudent);
    }
}

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.UserAgent).HasMaxLength(512);
        builder.Property(s => s.IpAddress).HasColumnType("inet");
        builder.Property(s => s.RevokedReason).HasMaxLength(64);

        builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => s.UserId).HasFilter("revoked_at IS NULL");
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();

        builder.HasOne(t => t.Session).WithMany().HasForeignKey(t => t.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UserTokenConfiguration : IEntityTypeConfiguration<UserToken>
{
    public void Configure(EntityTypeBuilder<UserToken> builder)
    {
        builder.ToTable("user_tokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Purpose).HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.Target).HasMaxLength(256).IsRequired();
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
        builder.Ignore(t => t.RemainingAttempts);

        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(t => new { t.UserId, t.Purpose }).HasFilter("consumed_at IS NULL");
        builder.HasIndex(t => t.TokenHash);
    }
}
