namespace LiberationFleet.Server.Domain.Entities;

public class ForumEventAttendee
{
    public int Id { get; set; }
    public int ForumPostId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ForumPost ForumPost { get; set; } = null!;
    public User User { get; set; } = null!;
}
