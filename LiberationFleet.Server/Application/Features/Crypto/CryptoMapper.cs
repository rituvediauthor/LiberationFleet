using LiberationFleet.Server.Application.Features.Crypto.Contracts;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Crypto;

public static class CryptoMapper
{
    public static UserKeyBundleDto MapKeyBundle(UserKeyBundle bundle) => new()
    {
        UserId = bundle.UserId,
        IdentityPublicKey = bundle.IdentityPublicKey,
        KeyVersion = bundle.KeyVersion,
        UpdatedAt = bundle.UpdatedAt
    };

    public static UserPrivateKeyBackupDto MapPrivateKeyBackup(UserPrivateKeyBackup backup) => new()
    {
        Salt = backup.Salt,
        Iv = backup.Iv,
        Ciphertext = backup.Ciphertext,
        KeyVersion = backup.KeyVersion
    };

    public static CrewKeyDistributionDto MapCrewKeyDistribution(CrewKeyDistribution distribution) => new()
    {
        CrewId = distribution.CrewId,
        UserId = distribution.UserId,
        KeyVersion = distribution.KeyVersion,
        WrappedCrewKey = distribution.WrappedCrewKey,
        WrapNonce = distribution.WrapNonce,
        WrappedByUserId = distribution.WrappedByUserId
    };

    public static FleetKeyDistributionDto MapFleetKeyDistribution(FleetKeyDistribution distribution) => new()
    {
        FleetId = distribution.FleetId,
        UserId = distribution.UserId,
        KeyVersion = distribution.KeyVersion,
        WrappedFleetKey = distribution.WrappedFleetKey,
        WrapNonce = distribution.WrapNonce,
        WrappedByUserId = distribution.WrappedByUserId
    };

    public static EncryptedContentEnvelopeDto MapEnvelope(EncryptedContentEnvelope envelope) => new()
    {
        ContentType = MapContentType(envelope.ContentType),
        ResourceId = envelope.ResourceId,
        CrewId = envelope.CrewId,
        FleetId = envelope.FleetId,
        AuthorUserId = envelope.AuthorUserId,
        KeyVersion = envelope.KeyVersion,
        Nonce = envelope.Nonce,
        Ciphertext = envelope.Ciphertext,
        UpdatedAt = envelope.UpdatedAt,
        StorageTier = envelope.StorageTier == EncryptedContentStorageTier.DeepFreeze ? "deepFreeze" : "hot"
    };

    public static EncryptedPayloadDto MapPayload(EncryptedContentEnvelope envelope) => new()
    {
        KeyVersion = envelope.KeyVersion,
        Nonce = envelope.Nonce,
        Ciphertext = envelope.Ciphertext
    };

    public static EncryptedContentType ToDomain(EncryptedContentTypeDto type) => type switch
    {
        EncryptedContentTypeDto.GiftLogEntry => EncryptedContentType.GiftLogEntry,
        EncryptedContentTypeDto.DirectMessage => EncryptedContentType.DirectMessage,
        EncryptedContentTypeDto.ChatRoomMessage => EncryptedContentType.ChatRoomMessage,
        EncryptedContentTypeDto.ForumPost => EncryptedContentType.ForumPost,
        EncryptedContentTypeDto.Proposal => EncryptedContentType.Proposal,
        EncryptedContentTypeDto.RulesDocument => EncryptedContentType.RulesDocument,
        EncryptedContentTypeDto.LibraryItem => EncryptedContentType.LibraryItem,
        EncryptedContentTypeDto.ImageAsset => EncryptedContentType.ImageAsset,
        EncryptedContentTypeDto.AudioAsset => EncryptedContentType.AudioAsset,
        EncryptedContentTypeDto.VideoAsset => EncryptedContentType.VideoAsset,
        EncryptedContentTypeDto.ProposalComment => EncryptedContentType.ProposalComment,
        EncryptedContentTypeDto.ForumComment => EncryptedContentType.ForumComment,
        EncryptedContentTypeDto.ChatRoomName => EncryptedContentType.ChatRoomName,
        EncryptedContentTypeDto.LibraryRequest => EncryptedContentType.LibraryRequest,
        EncryptedContentTypeDto.LibraryRequestMessage => EncryptedContentType.LibraryRequestMessage,
        EncryptedContentTypeDto.LibraryBrokenReport => EncryptedContentType.LibraryBrokenReport,
        EncryptedContentTypeDto.LibraryMaintenanceRecord => EncryptedContentType.LibraryMaintenanceRecord,
        EncryptedContentTypeDto.ProfileAvatar => EncryptedContentType.ProfileAvatar,
        EncryptedContentTypeDto.GiftComment => EncryptedContentType.GiftComment,
        EncryptedContentTypeDto.LibraryTask => EncryptedContentType.LibraryTask,
        EncryptedContentTypeDto.SeaMonster => EncryptedContentType.SeaMonster,
        EncryptedContentTypeDto.SeaMonsterOwnerCopy => EncryptedContentType.SeaMonsterOwnerCopy,
        _ => EncryptedContentType.GiftLogEntry
    };

    public static EncryptedContentTypeDto MapContentType(EncryptedContentType type) => type switch
    {
        EncryptedContentType.GiftLogEntry => EncryptedContentTypeDto.GiftLogEntry,
        EncryptedContentType.DirectMessage => EncryptedContentTypeDto.DirectMessage,
        EncryptedContentType.ChatRoomMessage => EncryptedContentTypeDto.ChatRoomMessage,
        EncryptedContentType.ForumPost => EncryptedContentTypeDto.ForumPost,
        EncryptedContentType.Proposal => EncryptedContentTypeDto.Proposal,
        EncryptedContentType.RulesDocument => EncryptedContentTypeDto.RulesDocument,
        EncryptedContentType.LibraryItem => EncryptedContentTypeDto.LibraryItem,
        EncryptedContentType.ImageAsset => EncryptedContentTypeDto.ImageAsset,
        EncryptedContentType.AudioAsset => EncryptedContentTypeDto.AudioAsset,
        EncryptedContentType.VideoAsset => EncryptedContentTypeDto.VideoAsset,
        EncryptedContentType.ProposalComment => EncryptedContentTypeDto.ProposalComment,
        EncryptedContentType.ForumComment => EncryptedContentTypeDto.ForumComment,
        EncryptedContentType.ChatRoomName => EncryptedContentTypeDto.ChatRoomName,
        EncryptedContentType.LibraryRequest => EncryptedContentTypeDto.LibraryRequest,
        EncryptedContentType.LibraryRequestMessage => EncryptedContentTypeDto.LibraryRequestMessage,
        EncryptedContentType.LibraryBrokenReport => EncryptedContentTypeDto.LibraryBrokenReport,
        EncryptedContentType.LibraryMaintenanceRecord => EncryptedContentTypeDto.LibraryMaintenanceRecord,
        EncryptedContentType.ProfileAvatar => EncryptedContentTypeDto.ProfileAvatar,
        EncryptedContentType.GiftComment => EncryptedContentTypeDto.GiftComment,
        EncryptedContentType.LibraryTask => EncryptedContentTypeDto.LibraryTask,
        EncryptedContentType.SeaMonster => EncryptedContentTypeDto.SeaMonster,
        EncryptedContentType.SeaMonsterOwnerCopy => EncryptedContentTypeDto.SeaMonsterOwnerCopy,
        _ => EncryptedContentTypeDto.GiftLogEntry
    };
}
