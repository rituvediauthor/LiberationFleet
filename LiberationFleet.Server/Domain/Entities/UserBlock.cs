namespace LiberationFleet.Server.Domain.Entities;

public class UserBlock
{
    public int Id { get; set; }
    public int BlockerUserId { get; set; }
    public int BlockedUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// Created from anonymous content. The blocker never learns who this is:
    /// lists and profiles mask the block until the blocker blocks the same person by name.
    /// </summary>
    public bool IsAnonymousSource { get; set; }

    public User Blocker { get; set; } = null!;
    public User Blocked { get; set; } = null!;
}
