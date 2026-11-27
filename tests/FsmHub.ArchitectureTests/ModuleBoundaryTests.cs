using System.Reflection;
using NetArchTest.Rules;

namespace FsmHub.ArchitectureTests;

/// <summary>Fait respecter le découpage du monolithe modulaire.</summary>
public sealed class ModuleBoundaryTests
{
    private static readonly Assembly Identity = typeof(FsmHub.Modules.Identity.IdentityModule).Assembly;
    private static readonly Assembly Groups = typeof(FsmHub.Modules.Groups.GroupsModule).Assembly;
    private static readonly Assembly Timetable = typeof(FsmHub.Modules.Timetable.TimetableModule).Assembly;
    private static readonly Assembly Resources = typeof(FsmHub.Modules.Resources.ResourcesModule).Assembly;
    private static readonly Assembly Announcements = typeof(FsmHub.Modules.Announcements.AnnouncementsModule).Assembly;
    private static readonly Assembly Communities = typeof(FsmHub.Modules.Communities.CommunitiesModule).Assembly;
    private static readonly Assembly Network = typeof(FsmHub.Modules.Network.NetworkModule).Assembly;
    private static readonly Assembly Search = typeof(FsmHub.Modules.Search.SearchModule).Assembly;
    private static readonly Assembly Notifications = typeof(FsmHub.Modules.Notifications.NotificationsModule).Assembly;
    private static readonly Assembly Classroom = typeof(FsmHub.Modules.Classroom.ClassroomModule).Assembly;
    private static readonly Assembly Interactions = typeof(FsmHub.Modules.Interactions.InteractionsModule).Assembly;
    private static readonly Assembly Traffic = typeof(FsmHub.Modules.Traffic.TrafficModule).Assembly;

    public static TheoryData<string, string> Modules => new()
    {
        { "Identity", "FsmHub.Modules.Identity" },
        { "Groups", "FsmHub.Modules.Groups" },
        { "Timetable", "FsmHub.Modules.Timetable" },
        { "Resources", "FsmHub.Modules.Resources" },
        { "Announcements", "FsmHub.Modules.Announcements" },
        { "Communities", "FsmHub.Modules.Communities" },
        { "Network", "FsmHub.Modules.Network" },
        { "Search", "FsmHub.Modules.Search" },
        { "Notifications", "FsmHub.Modules.Notifications" },
        { "Classroom", "FsmHub.Modules.Classroom" },
        { "Interactions", "FsmHub.Modules.Interactions" },
        { "Traffic", "FsmHub.Modules.Traffic" },
    };

    private static Assembly AssemblyOf(string module) => module switch
    {
        "Identity" => Identity,
        "Groups" => Groups,
        "Resources" => Resources,
        "Announcements" => Announcements,
        "Communities" => Communities,
        "Network" => Network,
        "Search" => Search,
        "Notifications" => Notifications,
        "Classroom" => Classroom,
        "Interactions" => Interactions,
        "Traffic" => Traffic,
        _ => Timetable,
    };

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_on_nothing_technical(string module, string root)
    {
        var result = Types.InAssembly(AssemblyOf(module))
            .That().ResideInNamespace($"{root}.Domain")
            .ShouldNot().HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "StackExchange.Redis",
                "FsmHub.Infrastructure",
                $"{root}.Application",
                $"{root}.Infrastructure",
                $"{root}.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_infrastructure_or_api(string module, string root)
    {
        var result = Types.InAssembly(AssemblyOf(module))
            .That().ResideInNamespace($"{root}.Application")
            .ShouldNot().HaveDependencyOnAny(
                "Microsoft.AspNetCore",
                "StackExchange.Redis",
                "Npgsql",
                "FsmHub.Infrastructure",
                $"{root}.Infrastructure",
                $"{root}.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Identity_only_uses_the_public_contracts_of_Groups()
    {
        var result = Types.InAssembly(Identity)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Groups_does_not_depend_on_Identity()
    {
        var result = Types.InAssembly(Groups)
            .ShouldNot().HaveDependencyOn("FsmHub.Modules.Identity")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []);
}

public sealed class TimetableBoundaryTests
{
    [Fact]
    public void Timetable_only_uses_the_public_contracts_of_other_modules()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Timetable.TimetableModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api",
                "FsmHub.Modules.Identity")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class ResourcesBoundaryTests
{
    [Fact]
    public void Resources_only_uses_the_public_contracts_of_other_modules()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Resources.ResourcesModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api",
                "FsmHub.Modules.Identity.Domain",
                "FsmHub.Modules.Identity.Application",
                "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Identity.Api",
                "FsmHub.Modules.Timetable.Domain",
                "FsmHub.Modules.Timetable.Application",
                "FsmHub.Modules.Timetable.Infrastructure",
                "FsmHub.Modules.Timetable.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class AnnouncementsBoundaryTests
{
    [Fact]
    public void Announcements_only_uses_the_public_contracts_of_other_modules()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Announcements.AnnouncementsModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api",
                "FsmHub.Modules.Identity.Domain",
                "FsmHub.Modules.Identity.Application",
                "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Identity.Api",
                "FsmHub.Modules.Resources.Domain",
                "FsmHub.Modules.Resources.Application",
                "FsmHub.Modules.Resources.Infrastructure",
                "FsmHub.Modules.Resources.Api",
                "FsmHub.Modules.Communities.Domain",
                "FsmHub.Modules.Communities.Application",
                "FsmHub.Modules.Communities.Infrastructure",
                "FsmHub.Modules.Communities.Api",
                "FsmHub.Modules.Timetable")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class InteractionsBoundaryTests
{
    /// <summary>Le moteur d'interactions ne connaît aucun module : il ne passe que par les contrats (accès décidés par chaque module).</summary>
    [Fact]
    public void Interactions_only_use_public_contracts()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Interactions.InteractionsModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Identity.Domain", "FsmHub.Modules.Identity.Application", "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Network.Domain", "FsmHub.Modules.Network.Application", "FsmHub.Modules.Network.Infrastructure",
                "FsmHub.Modules.Groups", "FsmHub.Modules.Timetable", "FsmHub.Modules.Resources", "FsmHub.Modules.Announcements",
                "FsmHub.Modules.Communities", "FsmHub.Modules.Search", "FsmHub.Modules.Classroom", "FsmHub.Modules.Notifications")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class ClassroomBoundaryTests
{
    /// <summary>Le Classroom n'accède aux autres modules que par leurs contrats (comptes, classes, matières, notifications).</summary>
    [Fact]
    public void Classroom_only_uses_public_contracts()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Classroom.ClassroomModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Identity.Domain", "FsmHub.Modules.Identity.Application", "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Groups.Domain", "FsmHub.Modules.Groups.Application", "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Timetable.Domain", "FsmHub.Modules.Timetable.Application", "FsmHub.Modules.Timetable.Infrastructure",
                "FsmHub.Modules.Notifications.Domain", "FsmHub.Modules.Notifications.Application", "FsmHub.Modules.Notifications.Infrastructure",
                "FsmHub.Modules.Resources", "FsmHub.Modules.Announcements", "FsmHub.Modules.Communities", "FsmHub.Modules.Network", "FsmHub.Modules.Search")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class NotificationsBoundaryTests
{
    /// <summary>Les notifications n'accèdent aux autres modules que par leurs contrats (vérification d'accès, audiences, blocages).</summary>
    [Fact]
    public void Notifications_only_use_public_contracts()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Notifications.NotificationsModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Identity.Domain", "FsmHub.Modules.Identity.Application", "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Network.Domain", "FsmHub.Modules.Network.Application", "FsmHub.Modules.Network.Infrastructure",
                "FsmHub.Modules.Groups", "FsmHub.Modules.Timetable", "FsmHub.Modules.Resources", "FsmHub.Modules.Announcements",
                "FsmHub.Modules.Communities", "FsmHub.Modules.Search", "FsmHub.Modules.Classroom")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class SearchBoundaryTests
{
    /// <summary>La recherche globale n'accède à aucune donnée des modules : seulement ISearchProvider (noyau commun) et les contrats.</summary>
    [Fact]
    public void Search_only_uses_providers_and_public_contracts()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Search.SearchModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Identity.Domain", "FsmHub.Modules.Identity.Application", "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Groups", "FsmHub.Modules.Timetable", "FsmHub.Modules.Resources", "FsmHub.Modules.Announcements",
                "FsmHub.Modules.Communities", "FsmHub.Modules.Network")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class NetworkBoundaryTests
{
    [Fact]
    public void Network_only_uses_the_public_contracts_of_other_modules()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Network.NetworkModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api",
                "FsmHub.Modules.Identity.Domain",
                "FsmHub.Modules.Identity.Application",
                "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Identity.Api",
                "FsmHub.Modules.Communities.Domain",
                "FsmHub.Modules.Communities.Application",
                "FsmHub.Modules.Communities.Infrastructure",
                "FsmHub.Modules.Communities.Api",
                "FsmHub.Modules.Resources.Domain",
                "FsmHub.Modules.Resources.Application",
                "FsmHub.Modules.Resources.Infrastructure",
                "FsmHub.Modules.Resources.Api",
                "FsmHub.Modules.Announcements",
                "FsmHub.Modules.Timetable")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

public sealed class CommunitiesBoundaryTests
{
    [Fact]
    public void Communities_only_uses_the_public_contracts_of_other_modules()
    {
        var result = Types.InAssembly(typeof(FsmHub.Modules.Communities.CommunitiesModule).Assembly)
            .ShouldNot().HaveDependencyOnAny(
                "FsmHub.Modules.Groups.Domain",
                "FsmHub.Modules.Groups.Application",
                "FsmHub.Modules.Groups.Infrastructure",
                "FsmHub.Modules.Groups.Api",
                "FsmHub.Modules.Identity.Domain",
                "FsmHub.Modules.Identity.Application",
                "FsmHub.Modules.Identity.Infrastructure",
                "FsmHub.Modules.Identity.Api",
                "FsmHub.Modules.Announcements",
                // Ressources : seul le contrat public (ressources jointes aux publications) est permis.
                "FsmHub.Modules.Resources.Domain",
                "FsmHub.Modules.Resources.Application",
                "FsmHub.Modules.Resources.Infrastructure",
                "FsmHub.Modules.Resources.Api",
                "FsmHub.Modules.Timetable")
            .GetResult();

        Assert.True(result.IsSuccessful, "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}

/// <summary>
/// Les schémas OpenAPI portent le nom court des types : deux types publics de même nom dans deux modules
/// fusionneraient leurs schémas (client généré faux).
/// </summary>
public sealed class OpenApiSchemaNameTests
{
    [Fact]
    public void Public_types_of_the_modules_have_unique_names()
    {
        var assemblies = new[]
        {
            typeof(FsmHub.Modules.Identity.IdentityModule).Assembly, typeof(FsmHub.Modules.Groups.GroupsModule).Assembly,
            typeof(FsmHub.Modules.Timetable.TimetableModule).Assembly, typeof(FsmHub.Modules.Resources.ResourcesModule).Assembly,
            typeof(FsmHub.Modules.Announcements.AnnouncementsModule).Assembly, typeof(FsmHub.Modules.Communities.CommunitiesModule).Assembly,
            typeof(FsmHub.Modules.Network.NetworkModule).Assembly, typeof(FsmHub.Modules.Search.SearchModule).Assembly,
            typeof(FsmHub.Modules.Notifications.NotificationsModule).Assembly, typeof(FsmHub.Modules.Classroom.ClassroomModule).Assembly,
            typeof(FsmHub.Modules.Interactions.InteractionsModule).Assembly,
        };
        var duplicates = assemblies.SelectMany(a => a.GetReferencedAssemblies().Where(r => r.Name!.StartsWith("FsmHub.Modules.", StringComparison.Ordinal))
                .Select(System.Reflection.Assembly.Load).Append(a))
            .Distinct()
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => !t.IsNested && (t.Namespace ?? string.Empty).StartsWith("FsmHub.Modules.", StringComparison.Ordinal))
            // Exposés par l'API : les énumérations, et les types des couches Application / Contracts (pas les entités).
            .Where(t => t.IsEnum || !(t.Namespace!.EndsWith(".Domain", StringComparison.Ordinal) || t.Namespace.EndsWith(".Infrastructure", StringComparison.Ordinal)))
            .Where(t => !(t.IsAbstract && t.IsSealed))
            .GroupBy(t => t.Name)
            .Where(g => g.Select(t => t.FullName).Distinct().Count() > 1 && !g.Key.EndsWith("Module", StringComparison.Ordinal))
            .Select(g => $"{g.Key} ({string.Join(", ", g.Select(t => t.Namespace))})")
            .ToList();

        Assert.True(duplicates.Count == 0, "Noms en double : " + string.Join("; ", duplicates));
    }
}
