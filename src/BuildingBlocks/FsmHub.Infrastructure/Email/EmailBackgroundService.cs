using FsmHub.SharedKernel.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Infrastructure.Email;

internal sealed partial class EmailBackgroundService(
    ChannelEmailQueue queue,
    IEmailSender sender,
    ILogger<EmailBackgroundService> logger) : BackgroundService
{
    private const int MaxAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    await sender.SendAsync(message, stoppingToken);
                    // Seul le domaine du destinataire est journalisé (pas d'adresse complète dans les logs).
                    LogSent(message.Subject, message.To[(message.To.LastIndexOf('@') + 1)..]);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogSendFailed(ex, message.Subject, attempt);
                    if (attempt < MaxAttempts)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(2 * attempt), stoppingToken);
                    }
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail « {Subject} » envoyé (domaine du destinataire : {Domain}).")]
    private partial void LogSent(string subject, string domain);

    [LoggerMessage(Level = LogLevel.Error, Message = "Échec d'envoi de l'e-mail « {Subject} » (tentative {Attempt}).")]
    private partial void LogSendFailed(Exception ex, string subject, int attempt);
}
