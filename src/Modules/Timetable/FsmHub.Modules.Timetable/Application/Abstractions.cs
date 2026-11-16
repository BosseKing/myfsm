using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>Accès en lecture aux données publiques d'EduPage (JSON, sans session).</summary>
internal interface IEduPageClient
{
    /// <summary>Emplois du temps publiés (un par semestre).</summary>
    Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken);

    /// <summary>Contenu complet d'un emploi du temps : classes, salles, cours, créneaux…</summary>
    Task<EduPageTimetableData> GetTimetableDataAsync(string timetableNumber, CancellationToken cancellationToken);
}

/// <summary>Verrou distribué : une seule synchronisation à la fois, même avec plusieurs instances.</summary>
internal interface ISyncLock
{
    /// <summary>Null si le verrou est déjà pris.</summary>
    Task<IAsyncDisposable?> TryAcquireAsync(string name, TimeSpan lease);
}
