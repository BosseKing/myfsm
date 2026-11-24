using FsmHub.Modules.Classroom.Api;
using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Classroom;

/// <summary>Module Classroom : cours des enseignants, supports, devoirs, rendus et notes (feature flag CLASSROOM_ENABLED).</summary>
public static class ClassroomModule
{
    public static IServiceCollection AddClassroomModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ClassroomOptions>(configuration.GetSection(ClassroomOptions.Section));
        services.AddDbContext<ClassroomDbContext>((sp, o) => ClassroomDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IClassroomDb>(sp => sp.GetRequiredService<ClassroomDbContext>());
        services.AddScoped<ClassroomAccess>();
        services.AddScoped<CourseFiles>();
        services.AddScoped<AssignmentService>();
        services.AddScoped<CourseService>();
        services.AddScoped<ContentService>();
        services.AddScoped<ExportService>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.ICourseAudience, CourseAudience>();
        services.AddScoped<FsmHub.Modules.Interactions.Contracts.IInteractionModule, ClassroomInteractions>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.INotificationSourceProvider, ClassroomNotificationSources>();
        services.AddScoped<FsmHub.Modules.Groups.Contracts.IGroupMembershipHandler, ClassroomGroupHandler>();
        services.AddScoped<FsmHub.SharedKernel.Abstractions.IStorageUsage, ClassroomStorageUsage>();
        services.AddSingleton<ClassroomWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<ClassroomWorker>());
        return services;
    }

    public static IEndpointRouteBuilder MapClassroomModule(this IEndpointRouteBuilder app) => app.MapClassroomEndpoints();

    public static Task MigrateClassroomDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<ClassroomDbContext>().Database.MigrateAsync(cancellationToken);
}
