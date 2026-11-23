namespace FsmHub.SharedKernel.Abstractions;

/// <summary>
/// Espace occupé par un module dans le stockage de fichiers (R2 en production : 10 Go gratuits partagés entre les
/// ressources, les vidéos des clubs et les rendus du Classroom).
/// </summary>
public interface IStorageUsage
{
    /// <summary>Libellé affiché à l'administration (« Ressources », « Vidéos et images des clubs »…).</summary>
    string Area { get; }

    Task<long> BytesAsync(CancellationToken cancellationToken = default);
}
