using FsmHub.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Migrations : une base neuve (celle de l'usine de test) est à jour pour chaque module, et chaque modèle correspond
/// exactement à ses migrations. Une entité modifiée sans migration fait échouer ce test.
/// Rappel pour les migrations futures (la production aura des données) : une colonne NOT NULL ajoutée à une table
/// existante doit avoir une valeur par défaut dans la migration.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MigrationsTests(FsmHubApiFactory factory)
{
    public static TheoryData<Type> Contexts =>
    [
        typeof(FsmHub.Modules.Groups.Infrastructure.GroupsDbContext),
        typeof(FsmHub.Modules.Identity.Infrastructure.Persistence.IdentityDbContext),
        typeof(FsmHub.Modules.Interactions.Infrastructure.InteractionsDbContext),
        typeof(FsmHub.Modules.Timetable.Infrastructure.TimetableDbContext),
        typeof(FsmHub.Modules.Resources.Infrastructure.ResourcesDbContext),
        typeof(FsmHub.Modules.Announcements.Infrastructure.AnnouncementsDbContext),
        typeof(FsmHub.Modules.Communities.Infrastructure.CommunitiesDbContext),
        typeof(FsmHub.Modules.Network.Infrastructure.NetworkDbContext),
        typeof(FsmHub.Modules.Search.Infrastructure.SearchDbContext),
        typeof(FsmHub.Modules.Notifications.Infrastructure.NotificationsDbContext),
        typeof(FsmHub.Modules.Classroom.Infrastructure.ClassroomDbContext),
    ];

    [Theory]
    [MemberData(nameof(Contexts))]
    public async Task Model_matches_migrations_and_database_is_up_to_date(Type context)
    {
        using var scope = factory.Services.CreateScope();
        var db = (DbContext)scope.ServiceProvider.GetRequiredService(context);

        Assert.False(db.Database.HasPendingModelChanges(), $"{context.Name} : modèle modifié sans migration.");
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
}
