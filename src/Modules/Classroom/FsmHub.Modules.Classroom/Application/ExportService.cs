using FsmHub.Modules.Classroom.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>Archive ZIP de tous les rendus d'un devoir : demandée ici, préparée en arrière-plan, gardée 24 h.</summary>
internal sealed class ExportService(IClassroomDb db, ClassroomAccess access, IFileStorage storage, TimeProvider clock)
{
    public async Task<ExportDto> RequestAsync(Caller caller, Guid assignmentId, CancellationToken ct)
    {
        var a = await TeacherAssignmentAsync(caller, assignmentId, ct);
        var running = await db.Exports.AsNoTracking()
            .Where(e => e.AssignmentId == a.Id && (e.Status == ExportStatus.EnAttente || e.Status == ExportStatus.EnCours))
            .FirstOrDefaultAsync(ct);
        if (running is not null)
        {
            return await ToDtoAsync(running);
        }

        var now = clock.GetUtcNow();
        var job = new ExportJob
        {
            Id = Guid.CreateVersion7(now),
            AssignmentId = a.Id,
            RequestedBy = caller.UserId,
            Status = ExportStatus.EnAttente,
            CreatedAt = now,
            ExpiresAt = now + ClassroomRules.ExportLifetime,
        };
        db.Exports.Add(job);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(job);
    }

    public async Task<ExportDto> GetAsync(Caller caller, Guid exportId, CancellationToken ct)
    {
        var job = await db.Exports.AsNoTracking().FirstOrDefaultAsync(e => e.Id == exportId, ct) ?? throw ClassroomException.NotFound("Archive introuvable.");
        await TeacherAssignmentAsync(caller, job.AssignmentId, ct);
        return await ToDtoAsync(job);
    }

    private async Task<ExportDto> ToDtoAsync(ExportJob job)
    {
        string? url = null;
        if (job.Status == ExportStatus.Pret && job.StorageKey is not null && job.ExpiresAt > clock.GetUtcNow())
        {
            url = await storage.GetPresignedDownloadUrlAsync(job.StorageKey, FileLimits.UrlValidity, $"rendus-{job.AssignmentId:N}.zip", inline: false, "application/zip");
        }

        return new ExportDto(job.Id, job.Status, job.FileCount, job.SizeBytes, url, job.ExpiresAt, job.Error);
    }

    private async Task<Assignment> TeacherAssignmentAsync(Caller caller, Guid assignmentId, CancellationToken ct)
    {
        var a = await db.Assignments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == assignmentId && !x.Deleted, ct) ?? throw ClassroomException.NotFound("Devoir introuvable.");
        var role = await access.RoleAsync(a.CourseId, caller, ct);
        if (!role.IsTeacher())
        {
            throw ClassroomException.NotFound("Devoir introuvable.");
        }

        return a;
    }
}
