using FluentValidation;
using FsmHub.Infrastructure.Email;
using FsmHub.Infrastructure.Files;
using FsmHub.Infrastructure.Http;
using FsmHub.Infrastructure.Security;
using FsmHub.Infrastructure.Storage;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace FsmHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFsmHubInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IUserContext, HttpUserContext>();

        // Messages FluentValidation par défaut en français.
        ValidatorOptions.Global.LanguageManager.Culture = new System.Globalization.CultureInfo("fr");

        // E-mails : file en mémoire + service d'arrière-plan qui envoie via SMTP (MailKit).
        services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ChannelEmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<ChannelEmailQueue>());
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddHostedService<EmailBackgroundService>();

        // Redis (connexion partagée, reconnexion automatique).
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var connectionString = configuration.GetConnectionString("Redis")
                ?? throw new InvalidOperationException("ConnectionStrings:Redis manquant.");
            var options = ConfigurationOptions.Parse(connectionString);
            options.AbortOnConnectFail = false;
            // Délais courts : si Redis tombe, les opérations (fail-open) échouent vite au lieu de
            // ralentir chaque requête de plusieurs secondes.
            options.ConnectTimeout = Math.Min(options.ConnectTimeout, 3000);
            options.AsyncTimeout = Math.Min(options.AsyncTimeout, 1000);
            options.SyncTimeout = Math.Min(options.SyncTimeout, 1000);
            return ConnectionMultiplexer.Connect(options);
        });

        // Stockage S3-compatible et traitement des fichiers déposés (ressources, pièces jointes).
        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.Section);
        services.AddSingleton<IFileStorage, S3FileStorage>();
        services.AddSingleton<IDocumentProcessor, SkiaDocumentProcessor>();
        services.AddSingleton<IFileUrlLimiter, RedisFileUrlLimiter>();
        services.AddSingleton<IHourlyQuota, RedisHourlyQuota>();
        services.TryAddSingleton<IRealtimeSessions, NoRealtimeSessions>();

        // Clés d'API (empreintes SHA-256).
        services.AddOptions<ApiKeyOptions>().BindConfiguration(ApiKeyOptions.Section);

        return services;
    }
}
