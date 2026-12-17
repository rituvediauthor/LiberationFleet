namespace LiberationFleet.Server.Domain.Enums;

public enum MutedContentType
{
    ChatRoom = 1,
    Forum = 2,
    Friend = 4,
    /// <summary>Resource id is the crew id. Blocks post notifications in that crew space.</summary>
    CrewSpace = 8,
    /// <summary>Resource id is the fleet id. Blocks post notifications in that fleet space.</summary>
    FleetSpace = 16,
    /// <summary>Resource id is the crew id. Blocks chat notifications for that crew.</summary>
    CrewChats = 32,
    /// <summary>Resource id is the fleet id. Blocks chat notifications for that fleet.</summary>
    FleetChats = 64
}
