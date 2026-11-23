using System.Collections.Concurrent;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Domain;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>Service push simulé : enregistre les messages par adresse d'abonnement ; adresses « expirées » configurables.</summary>
internal sealed class FakePushSender : IPushSender
{
    public ConcurrentQueue<(string Endpoint, PushMessage Message)> Sent { get; } = new();

    /// <summary>Adresses qui répondent 410 Gone (abonnement expiré).</summary>
    public ConcurrentDictionary<string, bool> Gone { get; } = new();

    /// <summary>Simule un service push en panne (exception).</summary>
    public volatile bool Broken;

    public bool Available => true;

    public string? PublicKey => "BFakePublicKeyForTests";

    public Task<PushOutcome> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken cancellationToken)
    {
        if (Broken)
        {
            throw new HttpRequestException("Service push injoignable (test).");
        }

        if (Gone.ContainsKey(subscription.Endpoint))
        {
            return Task.FromResult(PushOutcome.Gone);
        }

        Sent.Enqueue((subscription.Endpoint, message));
        return Task.FromResult(PushOutcome.Sent);
    }

    public IReadOnlyList<PushMessage> To(string endpoint) => Sent.Where(s => s.Endpoint == endpoint).Select(s => s.Message).ToList();
}
