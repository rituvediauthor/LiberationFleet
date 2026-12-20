namespace LiberationFleet.Server.Domain.Entities;

public class ForumPost
{
    public int Id { get; set; }
    public int? CrewId { get; set; }
    public int? FleetId { get; set; }
    public int AuthorUserId { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public bool IsAdultContent { get; set; }

    /// <summary>
    /// When set, the post is an event starting at this UTC time. Plaintext (unlike title/body)
    /// so the server can order upcoming events and deliver reminders.
    /// </summary>
    public DateTime? EventStartsAt { get; set; }

    public Crew? Crew { get; set; }
    public Fleet? Fleet { get; set; }
    public User AuthorUser { get; set; } = null!;
    public ICollection<ForumComment> Comments { get; set; } = new List<ForumComment>();
}
