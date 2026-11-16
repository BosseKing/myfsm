using System.Threading.Channels;
using FsmHub.SharedKernel.Abstractions;

namespace FsmHub.Infrastructure.Email;

/// <summary>
/// File en mémoire. Un e-mail perdu (crash) n'est pas grave ici : l'utilisateur peut redemander
/// un code. À remplacer par un outbox en base si on a besoin d'une garantie de livraison.
/// </summary>
internal sealed class ChannelEmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> _channel =
        Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(1_000) { FullMode = BoundedChannelFullMode.Wait });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public ValueTask EnqueueAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(message, cancellationToken);
}
