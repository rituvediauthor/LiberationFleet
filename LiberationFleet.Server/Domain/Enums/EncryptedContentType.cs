namespace LiberationFleet.Server.Domain.Enums;

/// <summary>
/// Identifies the kind of encrypted payload stored in <see cref="Entities.EncryptedContentEnvelope"/>.
/// Used for gift log today; reserved for future features.
/// </summary>
public enum EncryptedContentType
{
    GiftLogEntry = 0,
    DirectMessage = 1,
    ChatRoomMessage = 2,
    ForumPost = 3,
    Proposal = 5,
    RulesDocument = 6,
    LibraryItem = 7,
    ImageAsset = 8,
    AudioAsset = 9,
    VideoAsset = 10,
    ProposalComment = 11,
    ForumComment = 12,
    ChatRoomName = 14,
    LibraryRequest = 15,
    LibraryRequestMessage = 16,
    LibraryBrokenReport = 17,
    LibraryMaintenanceRecord = 18,
    ProfileAvatar = 19,
    GiftComment = 20,
    LibraryTask = 21,
    /// <summary>Sea monster / treasure map name + description under the owner's current crew key.</summary>
    SeaMonster = 22,
    /// <summary>Same payload under the owner's personal content key so it survives crew changes.</summary>
    SeaMonsterOwnerCopy = 23
}
