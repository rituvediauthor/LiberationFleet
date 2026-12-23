using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LiberationFleet.Server.Infrastructure.Persistence.Repositories;

public class ContentReportRepository(ApplicationDbContext context) : IContentReportRepository
{
    public async Task AddAsync(ContentReport report, CancellationToken cancellationToken = default) =>
        await context.ContentReports.AddAsync(report, cancellationToken);

    public async Task AddAccessLogAsync(ContentReportAccessLog log, CancellationToken cancellationToken = default) =>
        await context.ContentReportAccessLogs.AddAsync(log, cancellationToken);

    public Task<ContentReport?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        context.ContentReports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ContentReport>> ListOpenAsync(int limit, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 200);
        return await context.ContentReports
            .AsNoTracking()
            .Where(r => r.Status == ContentReportStatus.Received
                || r.Status == ContentReportStatus.QueuedForNcmec
                || r.Status == ContentReportStatus.EscalatedToVendor)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<ReportTargetAuthor?> GetTargetAuthorAsync(
        ContentReportTargetType targetType,
        int resourceId,
        CancellationToken cancellationToken = default)
    {
        switch (targetType)
        {
            case ContentReportTargetType.ChatMessage:
                return await context.ChatRoomMessages.AsNoTracking()
                    .Where(m => m.Id == resourceId)
                    .Select(m => new ReportTargetAuthor(m.AuthorUserId, m.IsAnonymous))
                    .FirstOrDefaultAsync(cancellationToken);
            case ContentReportTargetType.ForumPost:
                return await NamedAuthorAsync(
                    context.ForumPosts.Where(p => p.Id == resourceId).Select(p => p.AuthorUserId),
                    cancellationToken);
            case ContentReportTargetType.ForumComment:
                return await NamedAuthorAsync(
                    context.ForumComments.Where(c => c.Id == resourceId).Select(c => c.AuthorUserId),
                    cancellationToken);
            case ContentReportTargetType.DirectMessage:
                return await NamedAuthorAsync(
                    context.DirectMessages.Where(m => m.Id == resourceId).Select(m => m.AuthorUserId),
                    cancellationToken);
            case ContentReportTargetType.GiftComment:
                return await NamedAuthorAsync(
                    context.GiftComments.Where(c => c.Id == resourceId).Select(c => c.AuthorUserId),
                    cancellationToken);
            // Proposals and proposal comments are always shown without the author's identity.
            case ContentReportTargetType.Proposal:
                return await AnonymousAuthorAsync(
                    context.Proposals.Where(p => p.Id == resourceId).Select(p => p.AuthorUserId),
                    cancellationToken);
            case ContentReportTargetType.ProposalComment:
                return await AnonymousAuthorAsync(
                    context.ProposalComments.Where(c => c.Id == resourceId).Select(c => c.AuthorUserId),
                    cancellationToken);
            case ContentReportTargetType.UserProfile:
                return await NamedAuthorAsync(
                    context.Users.Where(u => u.Id == resourceId).Select(u => u.Id),
                    cancellationToken);
            case ContentReportTargetType.CrewProfile:
                return await NamedAuthorAsync(
                    context.Crews.Where(c => c.Id == resourceId && c.ImageSetByUserId != null)
                        .Select(c => c.ImageSetByUserId!.Value),
                    cancellationToken);
            case ContentReportTargetType.FleetProfile:
                return await NamedAuthorAsync(
                    context.Fleets.Where(f => f.Id == resourceId && f.ImageSetByUserId != null)
                        .Select(f => f.ImageSetByUserId!.Value),
                    cancellationToken);
            default:
                return null;
        }
    }

    private static async Task<ReportTargetAuthor?> NamedAuthorAsync(IQueryable<int> authorIds, CancellationToken cancellationToken)
    {
        var ids = await authorIds.Take(1).ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : new ReportTargetAuthor(ids[0], IsAnonymous: false);
    }

    private static async Task<ReportTargetAuthor?> AnonymousAuthorAsync(IQueryable<int> authorIds, CancellationToken cancellationToken)
    {
        var ids = await authorIds.Take(1).ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : new ReportTargetAuthor(ids[0], IsAnonymous: true);
    }

    public async Task SoftDeleteTargetAsync(
        ContentReportTargetType targetType,
        int resourceId,
        int? parentId,
        CancellationToken cancellationToken = default)
    {
        switch (targetType)
        {
            case ContentReportTargetType.ChatMessage:
            {
                var message = await context.ChatRoomMessages.FirstOrDefaultAsync(m => m.Id == resourceId, cancellationToken);
                if (message is not null)
                {
                    message.IsDeleted = true;
                    message.RemovedByModerator = true;
                }

                break;
            }
            case ContentReportTargetType.ForumPost:
            {
                var post = await context.ForumPosts.FirstOrDefaultAsync(p => p.Id == resourceId, cancellationToken);
                if (post is not null)
                {
                    post.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.ForumComment:
            {
                var comment = await context.ForumComments.FirstOrDefaultAsync(c => c.Id == resourceId, cancellationToken);
                if (comment is not null)
                {
                    comment.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.ProposalComment:
            {
                var comment = await context.ProposalComments.FirstOrDefaultAsync(c => c.Id == resourceId, cancellationToken);
                if (comment is not null)
                {
                    comment.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.Proposal:
            {
                var proposal = await context.Proposals.FirstOrDefaultAsync(p => p.Id == resourceId, cancellationToken);
                if (proposal is not null)
                {
                    proposal.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.DirectMessage:
            {
                var dm = await context.DirectMessages.FirstOrDefaultAsync(m => m.Id == resourceId, cancellationToken);
                if (dm is not null)
                {
                    dm.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.GiftComment:
            {
                var comment = await context.GiftComments.FirstOrDefaultAsync(c => c.Id == resourceId, cancellationToken);
                if (comment is not null)
                {
                    comment.IsDeleted = true;
                }

                break;
            }
            case ContentReportTargetType.UserProfile:
                break;
        }
    }

    public async Task<int> PurgeExpiredNonCsamEvidenceAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        retentionDays = Math.Clamp(retentionDays, 1, 3650);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var expired = await context.ContentReports
            .Where(r => r.CreatedAt < cutoff
                && r.Reason != ContentReportReason.ChildSexualExploitation
                && r.Status != ContentReportStatus.QueuedForNcmec
                && r.EscalatedToNcmecAt == null
                && r.EvidenceCiphertext != string.Empty)
            .ToListAsync(cancellationToken);

        foreach (var report in expired)
        {
            report.EvidenceCiphertext = string.Empty;
            report.EvidenceNonce = string.Empty;
            if (report.Status is ContentReportStatus.Received or ContentReportStatus.Actioned or ContentReportStatus.EscalatedToVendor)
            {
                report.Status = ContentReportStatus.Closed;
                report.ClosedAt ??= DateTime.UtcNow;
            }
        }

        return expired.Count;
    }
}
