using FsmHub.Modules.Resources.Domain;

namespace FsmHub.Modules.Resources.Application;

/// <summary>Matières d'une filière et d'un niveau. CanDeposit : l'appelant peut déposer à ce niveau.</summary>
public sealed record ResourceCatalogResponse(string Program, int Level, bool CanDeposit, IReadOnlyList<SubjectSummary> Subjects);

/// <summary>InTimetable : matière de l'emploi du temps en vigueur (sinon, matière d'un semestre précédent qui a des ressources).</summary>
public sealed record SubjectSummary(string Key, string Name, int ResourceCount, bool InTimetable);

/// <summary>
/// Uploader : « Yasmine B. », nom complet d'un enseignant, ou « Anonyme » (les modérateurs voient le vrai nom).
/// Status n'est utile qu'à l'auteur et aux modérateurs (les autres ne voient que les ressources visibles).
/// </summary>
public sealed record ResourceListItem(
    Guid Id,
    string Title,
    ResourceType Type,
    string SubjectKey,
    string SubjectName,
    string Program,
    int Level,
    int? ExamYear,
    ExamSession? ExamSession,
    string Uploader,
    bool UploaderIsTeacher,
    DateTimeOffset CreatedAt,
    int DownloadCount,
    FileKind FileKind,
    long FileSize,
    int? PageCount,
    bool Previewable,
    ResourceStatus Status);

public sealed record ResourcePage(IReadOnlyList<ResourceListItem> Items, int Total, int Page, int PageSize);

/// <summary>Détail d'une ressource, avec les droits de l'appelant.</summary>
public sealed record ResourceDetail(
    ResourceListItem Resource,
    string? Description,
    bool Anonymous,
    bool IsMine,
    bool CanModerate,
    int ReportCount,
    bool ReportedByMe,
    string? RemovalReason);

/// <summary>URL signée de courte durée (aperçu ou téléchargement).</summary>
public sealed record FileUrlResponse(string Url, string FileName, string ContentType, DateTimeOffset ExpiresAt);

/// <summary>
/// Fichier reçu (étape 1 du dépôt). ExistingResources : ressources déjà publiées avec exactement le même fichier
/// (empreinte SHA-256), à proposer à l'étudiant.
/// </summary>
public sealed record UploadedFileResponse(Guid FileId, FileKind Kind, long SizeBytes, int? PageCount, IReadOnlyList<ResourceListItem> ExistingResources);

/// <summary>AcceptRules : case « J'ai lu les règles » (pas de livres ni de documents protégés, pas de sujets à venir).</summary>
public sealed record CreateResourceRequest(
    Guid FileId,
    string Program,
    int Level,
    string SubjectKey,
    ResourceType Type,
    int? ExamYear,
    ExamSession? ExamSession,
    string Title,
    string? Description,
    bool Anonymous,
    bool AcceptRules);

public sealed record UpdateResourceRequest(
    string SubjectKey,
    ResourceType Type,
    int? ExamYear,
    ExamSession? ExamSession,
    string Title,
    string? Description,
    bool Anonymous);

/// <summary>Chiffres des ressources pour le tableau de bord de l'administration.</summary>
public sealed record ResourceStatsResponse(
    int Visible, int AddedLast7Days, int Hidden, int Reported, int Removed, long Downloads,
    IReadOnlyList<ResourceProgramStat> ByProgram, IReadOnlyList<ResourceListItem> MostDownloaded);

/// <summary>Ressources en ligne d'une filière et d'un niveau.</summary>
public sealed record ResourceProgramStat(string Program, int Level, int Visible, int AddedLast7Days, int Subjects);

public sealed record QuotaResponse(int Used, int Limit, DateTimeOffset ResetsAt);

/// <summary>Reason : motif (ContenuProtege bloque aussi le fichier). Note : explication obligatoire pour un retrait.</summary>
public sealed record ModerationRequest(ReportReason? Reason, string? Note);

/// <summary>Ressource à modérer : vrai déposant, signalements actifs par motif et commentaires.</summary>
public sealed record ModerationItem(
    ResourceListItem Resource,
    string RealUploader,
    int ReportCount,
    IReadOnlyDictionary<ReportReason, int> Reasons,
    IReadOnlyList<string> Comments);

/// <summary>Action : MasquageAutomatique, Retrait, Retablissement, SignalementsRejetes.</summary>
public sealed record ModerationEntryDto(string Action, string ModeratorName, ReportReason? Reason, string? Note, DateTimeOffset CreatedAt);

/// <summary>Sort : recent (défaut) ou downloads.</summary>
public sealed record ResourceQuery(
    string? Program,
    int? Level,
    string? Subject,
    ResourceType? Type,
    string? Q,
    string? Sort,
    int Page = 1,
    int PageSize = 20);
