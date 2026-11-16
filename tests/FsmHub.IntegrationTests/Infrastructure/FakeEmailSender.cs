using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FsmHub.SharedKernel.Abstractions;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>Capture les e-mails envoyés par le service d'arrière-plan.</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<EmailMessage>> _inbox = new(StringComparer.OrdinalIgnoreCase);

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _inbox.GetOrAdd(message.To, _ => new ConcurrentQueue<EmailMessage>()).Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>Attend le prochain e-mail adressé à <paramref name="to"/> (envoi asynchrone).</summary>
    public async Task<EmailMessage> WaitForNextAsync(string to, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            if (_inbox.TryGetValue(to, out var queue) && queue.TryDequeue(out var message))
            {
                return message;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"Aucun e-mail reçu pour {to}.");
    }

    public async Task<string> WaitForCodeAsync(string to)
    {
        var message = await WaitForNextAsync(to);
        return SixDigits().Match(message.TextBody).Value;
    }

    public bool HasPending(string to) => _inbox.TryGetValue(to, out var queue) && !queue.IsEmpty;

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex SixDigits();
}
