using System.Net.Http.Headers;
using FsmHub.Modules.Timetable.Api;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable;

/// <summary>
/// Module Timetable / EduPage. Étape actuelle : synchronisation des classes.
/// Étape suivante : emplois du temps et salles libres (mêmes données EduPage : cards, lessons, classrooms).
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

        services.AddHttpClient<IEduPageClient, EduPageClient>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<EduPageOptions>>().Value;
            http.BaseAddress = new Uri(o.BaseUrl.EndsWith('/') ? o.BaseUrl : o.BaseUrl + "/");
            http.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(o.UserAgent);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });

        services.AddSingleton<ISyncLock, RedisSyncLock>();
        services.AddScoped<EduPageClassSyncService>();
        services.AddHostedService<NightlyEduPageSyncService>();
        return services;
    }

    public static IEndpointRouteBuilder MapTimetableModule(this IEndpointRouteBuilder app) => app.MapTimetableEndpoints();
}
