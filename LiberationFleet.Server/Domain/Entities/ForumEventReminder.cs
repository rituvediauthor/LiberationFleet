namespace LiberationFleet.Server.Domain.Entities;

/// <summary>A user's personal "notify me N minutes before" reminder for an event post.</summary>
public class ForumEventReminder
{
    public int Id { get; set; }
    public int ForumPostId { get; set; }
    public int UserId { get; set; }
    public int MinutesBefore { get; set; }

    /// <summary>EventStartsAt minus MinutesBefore; recomputed when the event is rescheduled.</summary>
    public DateTime RemindAt { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ForumPost ForumPost { get; set; } = null!;
    public User User { get; set; } = null!;
}
