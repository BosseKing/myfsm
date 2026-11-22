namespace FsmHub.SharedKernel.Abstractions;

/// <summary>
/// Connexions temps réel (SignalR) ouvertes par session. Sessions révoquées (déconnexion, « tout déconnecter »,
/// suspension, retrait de la vérification, mot de passe changé) : leurs connexions sont fermées immédiatement.
/// </summary>
public interface IRealtimeSessions
{
    void Disconnect(IEnumerable<Guid> sessionIds);
}

/// <summary>Sans module temps réel : rien à fermer.</summary>
public sealed class NoRealtimeSessions : IRealtimeSessions
{
    public void Disconnect(IEnumerable<Guid> sessionIds)
    {
    }
}
