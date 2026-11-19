using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;

namespace FsmHub.UnitTests.Announcements;

public sealed class AnnouncementRulesTests
{
    private static readonly Guid MyClass = Guid.NewGuid();

    /// <summary>LEEA1ATD1TP1 : LEEA, niveau 1, section A, TD 1.</summary>
    private static readonly ClassProfile Me = new("LEEA", 1, "A", 1, MyClass);

    private static TargetSpec T(TargetKind kind, string? p = null, int? l = null, string? s = null, int? td = null, Guid? g = null) => new(kind, p, l, s, td, g);

    // ---------- Ciblage ----------

    [Theory]
    [InlineData(TargetKind.Fac, null, null, null, null, true)]
    [InlineData(TargetKind.Filiere, "LEEA", null, null, null, true)]
    [InlineData(TargetKind.Filiere, "LSI", null, null, null, false)]
    [InlineData(TargetKind.Niveau, "LEEA", 1, null, null, true)]
    [InlineData(TargetKind.Niveau, "LEEA", 2, null, null, false)]
    [InlineData(TargetKind.Section, "LEEA", 1, "A", null, true)]
    [InlineData(TargetKind.Section, "LEEA", 1, "B", null, false)]
    [InlineData(TargetKind.Section, "LEEA", 2, "A", null, false)]
    [InlineData(TargetKind.Td, "LEEA", 1, null, 1, true)]
    [InlineData(TargetKind.Td, "LEEA", 1, "A", 1, true)]
    [InlineData(TargetKind.Td, "LEEA", 1, null, 2, false)]
    [InlineData(TargetKind.Td, "LSI", 1, null, 1, false)]
    public void Target_matches_the_reader_class(TargetKind kind, string? program, int? level, string? section, int? td, bool expected) =>
        Assert.Equal(expected, TargetRules.Matches(T(kind, program, level, section, td), Me));

    [Fact]
    public void Class_target_matches_only_that_class()
    {
        Assert.True(TargetRules.Matches(T(TargetKind.Classe, g: MyClass), Me));
        Assert.False(TargetRules.Matches(T(TargetKind.Classe, g: Guid.NewGuid()), Me));
    }

    [Fact]
    public void Reader_without_class_only_gets_faculty_wide_announcements()
    {
        Assert.True(TargetRules.Matches(T(TargetKind.Fac), ClassProfile.None));
        Assert.False(TargetRules.Matches(T(TargetKind.Filiere, "LEEA"), ClassProfile.None));
        Assert.False(TargetRules.Matches(T(TargetKind.Classe, g: MyClass), ClassProfile.None));
        // Niveau sans section : une cible Section ne correspond jamais.
        Assert.False(TargetRules.Matches(T(TargetKind.Section, "LEEA", 1, "A"), Me with { Section = null }));
    }

    [Fact]
    public void Labels_are_short_and_readable()
    {
        Assert.Equal("Toute la fac", TargetRules.Label(T(TargetKind.Fac)));
        Assert.Equal("LEEA", TargetRules.Label(T(TargetKind.Filiere, "LEEA")));
        Assert.Equal("LEEA 1", TargetRules.Label(T(TargetKind.Niveau, "LEEA", 1)));
        Assert.Equal("LEEA 1 · Section A", TargetRules.Label(T(TargetKind.Section, "LEEA", 1, "A")));
        Assert.Equal("LEEA 1 · TD 2", TargetRules.Label(T(TargetKind.Td, "LEEA", 1, td: 2)));
        Assert.Equal("LEEA1ATD1TP1", TargetRules.Label(T(TargetKind.Classe, g: MyClass), "LEEA1ATD1TP1"));
    }

    // ---------- Qui publie quoi ----------

    [Fact]
    public void Delegate_targets_only_what_contains_their_class()
    {
        bool Can(TargetSpec t) => PublishPolicy.CanTarget("Delegue", Me, t);

        Assert.True(Can(T(TargetKind.Classe, g: MyClass)));
        Assert.True(Can(T(TargetKind.Td, "LEEA", 1, td: 1)));
        Assert.True(Can(T(TargetKind.Section, "LEEA", 1, "A")));
        Assert.True(Can(T(TargetKind.Niveau, "LEEA", 1)));

        Assert.False(Can(T(TargetKind.Classe, g: Guid.NewGuid())));   // autre classe (même TD)
        Assert.False(Can(T(TargetKind.Td, "LEEA", 1, td: 2)));        // autre TD de sa section
        Assert.False(Can(T(TargetKind.Section, "LEEA", 1, "B")));     // autre section
        Assert.False(Can(T(TargetKind.Niveau, "LEEA", 2)));           // autre niveau
        Assert.False(Can(T(TargetKind.Filiere, "LEEA")));             // jamais la filière entière
        Assert.False(Can(T(TargetKind.Fac)));
        Assert.False(PublishPolicy.CanTarget("Delegue", ClassProfile.None, T(TargetKind.Niveau, "LEEA", 1)));
    }

    [Fact]
    public void Faculty_wide_is_reserved_to_the_admin_and_students_never_publish()
    {
        Assert.True(PublishPolicy.CanTarget("Admin", ClassProfile.None, T(TargetKind.Fac)));
        Assert.False(PublishPolicy.CanTarget("Enseignant", ClassProfile.None, T(TargetKind.Fac)));
        Assert.True(PublishPolicy.CanTarget("Enseignant", ClassProfile.None, T(TargetKind.Section, "LSI", 2, "B")));
        Assert.True(PublishPolicy.CanTarget("Enseignant", ClassProfile.None, T(TargetKind.Classe, g: Guid.NewGuid())));
        Assert.False(PublishPolicy.CanPublish("Etudiant"));
        Assert.False(PublishPolicy.CanTarget("Etudiant", Me, T(TargetKind.Classe, g: MyClass)));
        Assert.True(PublishPolicy.CanPublish("Delegue"));
    }

    // ---------- Épinglage ----------

    private static readonly DateTimeOffset Now = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

    private static Announcement A(AuthorRole role, int minutesAgo, bool pinned = true, DateTimeOffset? pinnedUntil = null, DateTimeOffset? expiresAt = null) => new()
    {
        Id = Guid.NewGuid(),
        AuthorRole = role,
        CreatedAt = Now.AddMinutes(-minutesAgo),
        IsImportant = pinned,
        PinnedUntil = pinned ? pinnedUntil ?? Now.AddDays(3) : null,
        ExpiresAt = expiresAt,
        Status = AnnouncementStatus.Visible,
        Title = $"{role} {minutesAgo}",
    };

    [Fact]
    public void Three_pinned_at_most_sorted_by_author_role_then_newest()
    {
        var delegateNew = A(AuthorRole.Delegue, 1);
        var teacherOld = A(AuthorRole.Enseignant, 50);
        var teacherNew = A(AuthorRole.Enseignant, 5);
        var adminOld = A(AuthorRole.Admin, 100);
        var notPinned = A(AuthorRole.Admin, 0, pinned: false);
        var pinEnded = A(AuthorRole.Admin, 2, pinnedUntil: Now.AddMinutes(-1));
        var expired = A(AuthorRole.Admin, 3, expiresAt: Now.AddMinutes(-1));
        var removed = A(AuthorRole.Admin, 4);
        removed.Status = AnnouncementStatus.Retiree;

        var shown = PinRules.SelectShown([delegateNew, teacherOld, teacherNew, adminOld, notPinned, pinEnded, expired, removed], Now);

        Assert.Equal([adminOld, teacherNew, teacherOld], shown);
        Assert.Equal(AnnouncementLimits.MaxPinnedShown, shown.Count);
    }

    [Fact]
    public void Pinned_and_expired_states_follow_the_dates()
    {
        var a = A(AuthorRole.Delegue, 0, expiresAt: Now.AddDays(1));
        Assert.True(a.IsPinnedAt(Now));
        Assert.False(a.IsPinnedAt(Now.AddDays(4)));     // fin de l'épinglage
        Assert.True(a.IsExpiredAt(Now.AddDays(1)));
        Assert.False(a.IsPinnedAt(Now.AddDays(1)));     // expirée : plus épinglée
    }

    // ---------- Texte ----------

    [Fact]
    public void Text_is_normalized()
    {
        Assert.Equal("Bonjour\n\n- un\n- deux", AnnouncementText.Normalize("  Bonjour\r\n\r\n\r\n\r\n- un\r\n- deux \n\n"));
        Assert.Equal(string.Empty, AnnouncementText.Normalize(null));
    }

    [Fact]
    public void Excerpt_removes_markdown_syntax()
    {
        var excerpt = AnnouncementService.Excerpt("**Examen** reporté\n\n- Salle [101](https://fsm.rnu.tn/plan)\n1. Apporter la carte");
        Assert.Equal("Examen reporté Salle 101 Apporter la carte", excerpt);
        Assert.EndsWith("…", AnnouncementService.Excerpt(new string('a', 300)));
    }

    [Fact]
    public void Students_are_shown_with_an_initial_staff_with_full_name()
    {
        Assert.Equal("Yasmine B.", AuthorNames.Display("Yasmine", "Ben Ali", "Delegue"));
        Assert.Equal("Yasmine B.", AuthorNames.Display("Yasmine", "ben Ali", "Etudiant"));
        Assert.Equal("Karim Ben Salah", AuthorNames.Display("Karim", "Ben Salah", "Enseignant"));
        Assert.Equal("Sami Admin", AuthorNames.Display("Sami", "Admin", "Admin"));
    }
}
