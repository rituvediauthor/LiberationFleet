using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Common.Interfaces.Persistence;

public interface IForumEventRepository
{
    /// <summary>Event posts starting after <paramref name="utcNow"/>, soonest first.</summary>
    Task<IReadOnlyList<ForumPost>> GetUpcomingAsync(
        int? crewId,
        int? fleetId,
        DateTime utcNow,
        int limit,
        bool excludeAdultContent,
        IReadOnlyCollection<int>? excludeAuthorUserIds,
        CancellationToken cancellationToken = default);

    Task<Dictionary<int, int>> GetAttendeeCountsAsync(IEnumerable<int> postIds, CancellationToken cancellationToken = default);
    Task<HashSet<int>> GetAttendingPostIdsAsync(int userId, IEnumerable<int> postIds, CancellationToken cancellationToken = default);
    Task<ForumEventAttendee?> GetAttendeeAsync(int postId, int userId, CancellationToken cancellationToken = default);
    Task AddAttendeeAsync(ForumEventAttendee attendee, CancellationToken cancellationToken = default);
    void RemoveAttendee(ForumEventAttendee attendee);
    Task<IReadOnlyList<(int UserId, string Username, string? AvatarResourceId)>> GetAttendeesAsync(
        int postId,
        CancellationToken cancellationToken = default);

    Task<ForumEventReminder?> GetReminderAsync(int postId, int userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ForumEventReminder>> GetRemindersForPostAsync(int postId, CancellationToken cancellationToken = default);
    Task AddReminderAsync(ForumEventReminder reminder, CancellationToken cancellationToken = default);
    void RemoveReminder(ForumEventReminder reminder);

    /// <summary>Unsent reminders whose time has come, with their post loaded.</summary>
    Task<IReadOnlyList<ForumEventReminder>> GetDueRemindersAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>Drop attendance and reminders when a post stops being an event.</summary>
    Task RemoveEventDataForPostAsync(int postId, CancellationToken cancellationToken = default);
}
