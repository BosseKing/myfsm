namespace FsmHub.SharedKernel.Abstractions;

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

/// <summary>File d'envoi d'e-mails en arrière-plan (ne bloque pas la requête HTTP).</summary>
public interface IEmailQueue
{
    ValueTask EnqueueAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Envoi effectif (SMTP en production, remplacé par un faux dans les tests).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
