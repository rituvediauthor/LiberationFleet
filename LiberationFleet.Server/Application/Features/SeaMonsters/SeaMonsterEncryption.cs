using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

/// <summary>
/// Sea monster / treasure map names and descriptions are E2EE. The owner's client sends two
/// ciphertexts of <c>{ name, description }</c>: one under their current crew key (readable by
/// crewmates) and one under their personal content key (lets the owner re-key after changing crews).
/// The server only stores and routes ciphertext.
/// </summary>
public static class SeaMonsterEncryption
{
    public const int MaxCiphertextChars = 64 * 1024;

    public static string? Validate(SeaMonsterEncryptedContentRequest? encrypted, int? ownerCrewId)
    {
        if (encrypted?.OwnerCopy is not { } owner || IsBlank(owner))
        {
            return "Encrypted name and description are required.";
        }

        if (owner.Ciphertext.Length > MaxCiphertextChars)
        {
            return "Encrypted content is too large.";
        }

        if (ownerCrewId is not int crewId)
        {
            return null;
        }

        if (encrypted.CrewCopy is not { } crew || IsBlank(crew))
        {
            return "Encrypted crew copy is required.";
        }

        if (crew.CrewId != crewId)
        {
            return "Encrypt with your current crew's key.";
        }

        return crew.Ciphertext.Length > MaxCiphertextChars ? "Encrypted content is too large." : null;
    }

    /// <summary>Call after <see cref="Validate"/> succeeds and the monster has an Id.</summary>
    public static async Task StoreAsync(
        ICryptoRepository crypto,
        SeaMonster monster,
        SeaMonsterEncryptedContentRequest encrypted,
        int? ownerCrewId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var resourceId = monster.Id.ToString();
        await crypto.UpsertEnvelopeAsync(
            Envelope(EncryptedContentType.SeaMonsterOwnerCopy, resourceId, null, monster.UserId, encrypted.OwnerCopy!, now),
            cancellationToken);

        if (ownerCrewId.HasValue)
        {
            await crypto.UpsertEnvelopeAsync(
                Envelope(EncryptedContentType.SeaMonster, resourceId, ownerCrewId, monster.UserId, encrypted.CrewCopy!, now),
                cancellationToken);
        }
        else
        {
            // Owner left their crew: the former crew should no longer hold a readable copy.
            await crypto.DeleteEnvelopesAsync(EncryptedContentType.SeaMonster, [resourceId], cancellationToken);
        }

        monster.Name = string.Empty;
        monster.Description = null;
        monster.HasEncryptedContent = true;
    }

    /// <summary>Attach only the ciphertext the viewer may read.</summary>
    public static async Task AttachAsync(
        ICryptoRepository crypto,
        IReadOnlyList<SeaMonsterDto> monsters,
        int viewerUserId,
        int? viewerCrewId,
        CancellationToken cancellationToken)
    {
        var encrypted = monsters.Where(m => m.HasEncryptedContent).ToList();
        if (encrypted.Count == 0)
        {
            return;
        }

        var ids = encrypted.Select(m => m.Id.ToString()).Distinct().ToList();
        var crewCopies = (await crypto.GetEnvelopesAsync(
                EncryptedContentType.SeaMonster,
                ids,
                cancellationToken: cancellationToken))
            .ToDictionary(e => e.ResourceId);

        var ownedIds = encrypted.Where(m => m.UserId == viewerUserId).Select(m => m.Id.ToString()).ToList();
        var ownerCopies = ownedIds.Count == 0
            ? new Dictionary<string, EncryptedContentEnvelope>()
            : (await crypto.GetEnvelopesAsync(
                    EncryptedContentType.SeaMonsterOwnerCopy,
                    ownedIds,
                    authorUserId: viewerUserId,
                    cancellationToken: cancellationToken))
                .ToDictionary(e => e.ResourceId);

        foreach (var monster in encrypted)
        {
            var id = monster.Id.ToString();
            var isOwner = monster.UserId == viewerUserId;
            if (crewCopies.TryGetValue(id, out var crew))
            {
                if (viewerCrewId.HasValue && crew.CrewId == viewerCrewId)
                {
                    monster.EncryptedContent = ToDto(crew);
                }

                if (isOwner)
                {
                    monster.CrewCopyCrewId = crew.CrewId;
                }
            }

            if (isOwner && ownerCopies.TryGetValue(id, out var owner))
            {
                monster.OwnerEncryptedContent = ToDto(owner);
            }
        }
    }

    public static async Task AttachToAttacksAsync(
        ICryptoRepository crypto,
        IReadOnlyList<SeaMonsterAttackDto> attacks,
        int viewerCrewId,
        CancellationToken cancellationToken)
    {
        if (attacks.Count == 0)
        {
            return;
        }

        var envelopes = (await crypto.GetEnvelopesAsync(
                EncryptedContentType.SeaMonster,
                attacks.Select(a => a.MonsterId.ToString()).Distinct().ToList(),
                crewId: viewerCrewId,
                cancellationToken: cancellationToken))
            .ToDictionary(e => e.ResourceId);
        foreach (var attack in attacks)
        {
            if (envelopes.TryGetValue(attack.MonsterId.ToString(), out var envelope))
            {
                attack.EncryptedContent = ToDto(envelope);
            }
        }
    }

    private static bool IsBlank(SeaMonsterEncryptedContentDto payload) =>
        string.IsNullOrWhiteSpace(payload.Nonce) || string.IsNullOrWhiteSpace(payload.Ciphertext);

    private static EncryptedContentEnvelope Envelope(
        EncryptedContentType type,
        string resourceId,
        int? crewId,
        int authorUserId,
        SeaMonsterEncryptedContentDto payload,
        DateTime now)
    {
        var ciphertext = payload.Ciphertext.Trim();
        return new EncryptedContentEnvelope
        {
            ContentType = type,
            ResourceId = resourceId,
            CrewId = crewId,
            AuthorUserId = authorUserId,
            KeyVersion = payload.KeyVersion <= 0 ? 1 : payload.KeyVersion,
            Nonce = payload.Nonce.Trim(),
            Ciphertext = ciphertext,
            CiphertextCharLength = ciphertext.Length,
            StorageTier = EncryptedContentStorageTier.Hot,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static SeaMonsterEncryptedContentDto ToDto(EncryptedContentEnvelope envelope) => new()
    {
        CrewId = envelope.CrewId,
        KeyVersion = envelope.KeyVersion,
        Nonce = envelope.Nonce,
        Ciphertext = envelope.Ciphertext
    };
}
