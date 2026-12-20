using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.Forums;

/// <summary>Shared rules for event posts (crew and fleet spaces).</summary>
public static class ForumEvents
{
    public const int MaxReminderMinutes = 30 * 24 * 60;
    public const int UpcomingLimit = 20;
    private static readonly TimeSpan MaxScheduleAhead = TimeSpan.FromDays(2 * 366);

    public static DateTime? AsUtc(DateTime? value) =>
        value switch
        {
            null => null,
            { Kind: DateTimeKind.Utc } utc => utc,
            { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
            { } unspecified => DateTime.SpecifyKind(unspecified, DateTimeKind.Utc)
        };

    /// <summary>
    /// Validates a requested start time. An unchanged start (editing other content of a
    /// past event) is allowed; a new or moved start must be in the future.
    /// </summary>
    public static string? ValidateStart(DateTime? requested, DateTime? current, DateTime utcNow)
    {
        var startsAt = AsUtc(requested);
        if (startsAt is null || startsAt == AsUtc(current))
        {
            return null;
        }

        if (startsAt <= utcNow)
        {
            return "Event time must be in the future.";
        }

        return startsAt > utcNow + MaxScheduleAhead
            ? "Event time must be within the next two years."
            : null;
    }

    /// <summary>
    /// Applies a validated start time to an existing post: clearing it drops attendance and
    /// reminders, moving it re-times every reminder (re-arming ones that are now in the future).
    /// </summary>
    public static async Task ApplyScheduleAsync(
        IForumEventRepository events,
        ForumPost post,
        DateTime? requested,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var startsAt = AsUtc(requested);
        var current = AsUtc(post.EventStartsAt);
        if (startsAt == current)
        {
            return;
        }

        post.EventStartsAt = startsAt;
        if (startsAt is null)
        {
            await events.RemoveEventDataForPostAsync(post.Id, cancellationToken);
            return;
        }

        foreach (var reminder in await events.GetRemindersForPostAsync(post.Id, cancellationToken))
        {
            reminder.RemindAt = startsAt.Value.AddMinutes(-reminder.MinutesBefore);
            if (reminder.RemindAt > utcNow)
            {
                reminder.SentAt = null;
            }
        }
    }

    /// <summary>Fills attendance fields on event posts.</summary>
    public static async Task DecorateAsync(
        IForumEventRepository events,
        IReadOnlyList<ForumListItemDto> items,
        int viewerUserId,
        CancellationToken cancellationToken)
    {
        var eventIds = items.Where(i => i.EventStartsAt.HasValue).Select(i => i.Id).ToList();
        if (eventIds.Count == 0)
        {
            return;
        }

        var counts = await events.GetAttendeeCountsAsync(eventIds, cancellationToken);
        var attending = await events.GetAttendingPostIdsAsync(viewerUserId, eventIds, cancellationToken);
        foreach (var item in items.Where(i => i.EventStartsAt.HasValue))
        {
            counts.TryGetValue(item.Id, out var count);
            item.AttendeeCount = count;
            item.IsAttending = attending.Contains(item.Id);
        }
    }

    public static async Task DecorateDetailAsync(
        IForumEventRepository events,
        ForumDetailDto detail,
        int viewerUserId,
        CancellationToken cancellationToken)
    {
        if (!detail.EventStartsAt.HasValue)
        {
            return;
        }

        await DecorateAsync(events, [detail], viewerUserId, cancellationToken);
        var reminder = await events.GetReminderAsync(detail.Id, viewerUserId, cancellationToken);
        detail.MyReminderMinutesBefore = reminder?.MinutesBefore;
    }

    public static string DescribeLeadTime(TimeSpan remaining)
    {
        var totalMinutes = (int)Math.Round(remaining.TotalMinutes);
        if (totalMinutes <= 0)
        {
            return "is starting now";
        }

        var days = totalMinutes / (24 * 60);
        var hours = totalMinutes % (24 * 60) / 60;
        var minutes = totalMinutes % 60;
        var parts = new List<string>();
        if (days > 0)
        {
            parts.Add(days == 1 ? "1 day" : $"{days} days");
        }

        if (hours > 0)
        {
            parts.Add(hours == 1 ? "1 hour" : $"{hours} hours");
        }

        if (minutes > 0 && days == 0)
        {
            parts.Add(minutes == 1 ? "1 minute" : $"{minutes} minutes");
        }

        return "starts in " + string.Join(" ", parts);
    }
}
