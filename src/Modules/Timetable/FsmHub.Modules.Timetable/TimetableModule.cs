using System.Net.Http.Headers;
using FsmHub.Modules.Timetable.Api;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable;

/// <summary>
/// Module Timetable / EduPage : synchronisation nocturne des classes, et occupation des salles
/// (feature flag Timetable:RoomOccupancy:Enabled, désactivé par défaut), et emploi du temps par classe.
/// </summary>
public static class TimetableModule
{
    public static IServiceCollection AddTimetableModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EduPageOptions>()
            .BindConfiguration(EduPageOptions.Section)
            .ValidateDataAnnotations()
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.Sync.TimeZone, out _), "EduPage:Sync:TimeZone inconnu.")
            .Validate(o => TimeOnly.TryParseExact(o.Sync.DailyAt, "HH:mm", out _), "EduPage:Sync:DailyAt doit être au format HH:mm.")
            .ValidateOnStart();
        services.AddOptions<RoomOccupancyOptions>().BindConfiguration(RoomOccupancyOptions.Section);

        services.AddHttpClient<IEduPageClient, EduPageClient>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<EduPageOptions>>().Value;
            http.BaseAddress = new Uri(o.BaseUrl.EndsWith('/') ? o.BaseUrl : o.BaseUrl + "/");
            http.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(o.UserAgent);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });

        services.AddDbContext<TimetableDbContext>((sp, o) => TimetableDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddMemoryCache();
        services.AddScoped<RoomService>();
        services.AddScoped<IRoomCatalog>(sp => sp.GetRequiredService<RoomService>());
        services.AddScoped<FsmHub.SharedKernel.Search.ISearchProvider, RoomSearchProvider>();
        services.AddSingleton<IRoomDayCache, RedisRoomDayCache>();
        services.AddScoped<IClassTimetableStore, ClassTimetableStore>();
        services.AddScoped<FsmHub.Modules.Timetable.Contracts.ISubjectCatalog, SubjectCatalog>();
        services.AddSingleton<IClassTimetableCache, RedisClassTimetableCache>();
        services.AddScoped<ClassTimetableService>();
        services.AddScoped<IClassTimetableImporter>(sp => sp.GetRequiredService<ClassTimetableService>());

        services.AddSingleton<ISyncLock, RedisSyncLock>();
        services.AddScoped<EduPageClassSyncService>();
        services.AddHostedService<NightlyEduPageSyncService>();
        services.AddSingleton<TimetableCatchUpService>();
        services.AddSingleton<ITimetableCatchUp>(sp => sp.GetRequiredService<TimetableCatchUpService>());
        services.AddHostedService(sp => sp.GetRequiredService<TimetableCatchUpService>());
        return services;
    }

    public static IEndpointRouteBuilder MapTimetableModule(this IEndpointRouteBuilder app)
    {
        app.MapTimetableEndpoints();
        app.MapClassTimetableEndpoints();
        app.MapRoomsEndpoints();
        return app;
    }

    public static Task MigrateTimetableDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<TimetableDbContext>().Database.MigrateAsync(cancellationToken);
}
