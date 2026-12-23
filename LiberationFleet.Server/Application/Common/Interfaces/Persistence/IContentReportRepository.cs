using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Common.Interfaces.Persistence;

public interface IContentReportRepository
{
    Task AddAsync(ContentReport report, CancellationToken cancellationToken = default);
    Task AddAccessLogAsync(ContentReportAccessLog log, CancellationToken cancellationToken = default);
    Task<ContentReport?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContentReport>> ListOpenAsync(int limit, CancellationToken cancellationToken = default);
    /// <summary>
    /// Authoritative author of the reported item. Null when the target has no single author
    /// (or no recorded image setter) or does not exist.
    /// </summary>
    Task<ReportTargetAuthor?> GetTargetAuthorAsync(
        ContentReportTargetType targetType,
        int resourceId,
        CancellationToken cancellationToken = default);

    Task SoftDeleteTargetAsync(
        ContentReportTargetType targetType,
        int resourceId,
        int? parentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears sealed evidence for expired non-CSAM reports (does not delete CSAM / NCMEC-queued packets).
    /// Returns number of reports purged.
    /// </summary>
    Task<int> PurgeExpiredNonCsamEvidenceAsync(int retentionDays, CancellationToken cancellationToken = default);
}

/// <param name="IsAnonymous">The reporter saw this content without the author's identity.</param>
public record ReportTargetAuthor(int UserId, bool IsAnonymous);
