namespace FsmHub.SharedKernel.Abstractions;

/// <summary>Compteur par compte et par heure (fenêtre d'une heure calendaire). Panne du stockage : on laisse passer.</summary>
public interface IHourlyQuota
{
    /// <summary>Vrai si l'action est encore permise (le compteur est incrémenté).</summary>
    Task<bool> TryAcquireAsync(string bucket, Guid userId, int limit);
}
