using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LiberationFleet.Server.Infrastructure.Persistence.Repositories;

public class ForumEventRepository(ApplicationDbContext context) : IForumEventRepository
{
    public async Task<IReadOnlyList<ForumPost>> GetUpcomingAsync(
        int? crewId,
        int? fleetId,
        DateTime utcNow,
        int limit,
        bool excludeAdultContent,
        IReadOnlyCollection<int>? excludeAuthorUserIds,
        CancellationToken cancellationToken = default)
    {
        var query = context.ForumPosts
            .AsNoTracking()
            .Include(p => p.AuthorUser)
            .Where(p => !p.IsDeleted && p.EventStartsAt != null && p.EventStartsAt > utcNow);

        query = crewId.HasValue
            ? query.Where(p => p.CrewId == crewId.Value)
            : query.Where(p => p.FleetId == fleetId);

        if (excludeAdultContent)
        {
            query = query.Where(p => !p.IsAdultContent);
        }

        if (excludeAuthorUserIds is { Count: > 0 })
        {
            query = query.Where(p => !excludeAuthorUserIds.Contains(p.AuthorUserId));
        }

        return await query
            .OrderBy(p => p.EventStartsAt)
            .ThenBy(p => p.Id)
            .Take(Math.Max(1, limit))
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<int, int>> GetAttendeeCountsAsync(
        IEnumerable<int> postIds,
        CancellationToken cancellationToken = default)
    {
        var ids = postIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        return await context.ForumEventAttendees
            .Where(a => ids.Contains(a.ForumPostId))
            .GroupBy(a => a.ForumPostId)
            .Select(g => new { PostId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PostId, x => x.Count, cancellationToken);
    }

    public async Task<HashSet<int>> GetAttendingPostIdsAsync(
        int userId,
        IEnumerable<int> postIds,
        CancellationToken cancellationToken = default)
    {
        var ids = postIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var attending = await context.ForumEventAttendees
            .Where(a => a.UserId == userId && ids.Contains(a.ForumPostId))
            .Select(a => a.ForumPostId)
            .ToListAsync(cancellationToken);
        return attending.ToHashSet();
    }

    public Task<ForumEventAttendee?> GetAttendeeAsync(int postId, int userId, CancellationToken cancellationToken = default) =>
        context.ForumEventAttendees.FirstOrDefaultAsync(
            a => a.ForumPostId == postId && a.UserId == userId,
            cancellationToken);

    public async Task AddAttendeeAsync(ForumEventAttendee attendee, CancellationToken cancellationToken = default) =>
        await context.ForumEventAttendees.AddAsync(attendee, cancellationToken);

    public void RemoveAttendee(ForumEventAttendee attendee) => context.ForumEventAttendees.Remove(attendee);

    public async Task<IReadOnlyList<(int UserId, string Username, string? AvatarResourceId)>> GetAttendeesAsync(
        int postId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.ForumEventAttendees
            .AsNoTracking()
            .Where(a => a.ForumPostId == postId)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new { a.UserId, a.User.DisplayName, a.User.Username, a.User.AvatarResourceId })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.UserId, UserDisplay.Name(r.DisplayName, r.Username), r.AvatarResourceId)).ToList();
    }

    public Task<ForumEventReminder?> GetReminderAsync(int postId, int userId, CancellationToken cancellationToken = default) =>
        context.ForumEventReminders.FirstOrDefaultAsync(
            r => r.ForumPostId == postId && r.UserId == userId,
            cancellationToken);

    public async Task<IReadOnlyList<ForumEventReminder>> GetRemindersForPostAsync(
        int postId,
        CancellationToken cancellationToken = default) =>
        await context.ForumEventReminders
            .Where(r => r.ForumPostId == postId)
            .ToListAsync(cancellationToken);

    public async Task AddReminderAsync(ForumEventReminder reminder, CancellationToken cancellationToken = default) =>
        await context.ForumEventReminders.AddAsync(reminder, cancellationToken);

    public void RemoveReminder(ForumEventReminder reminder) => context.ForumEventReminders.Remove(reminder);

    public async Task<IReadOnlyList<ForumEventReminder>> GetDueRemindersAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default) =>
        await context.ForumEventReminders
            .Include(r => r.ForumPost)
            .Where(r => r.SentAt == null && r.RemindAt <= utcNow)
            .OrderBy(r => r.RemindAt)
            .Take(Math.Max(1, batchSize))
            .ToListAsync(cancellationToken);

    public async Task RemoveEventDataForPostAsync(int postId, CancellationToken cancellationToken = default)
    {
        var attendees = await context.ForumEventAttendees.Where(a => a.ForumPostId == postId).ToListAsync(cancellationToken);
        var reminders = await context.ForumEventReminders.Where(r => r.ForumPostId == postId).ToListAsync(cancellationToken);
        context.ForumEventAttendees.RemoveRange(attendees);
        context.ForumEventReminders.RemoveRange(reminders);
    }
}
