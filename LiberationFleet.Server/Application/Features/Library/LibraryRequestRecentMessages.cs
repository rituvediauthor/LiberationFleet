using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Library.Contracts;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Library;

public static class LibraryRequestRecentMessages
{
    public const int PreviewLimit = 5;

    public static async Task AttachAsync(
        IReadOnlyList<LibraryRequestListItemDto> items,
        int crewId,
        ILibraryRepository libraryRepository,
        ICryptoRepository cryptoRepository,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return;
        }

        var requestIds = items.Select(i => i.RequestId).ToList();
        var messagesByRequest = await libraryRepository.GetLatestRequestMessagesForRequestsAsync(
            requestIds,
            PreviewLimit,
            cancellationToken);

        var allMessages = messagesByRequest.Values.SelectMany(m => m).ToList();
        if (allMessages.Count == 0)
        {
            return;
        }

        var resourceIds = allMessages.Select(m => m.Id.ToString()).ToList();
        var envelopes = await cryptoRepository.GetEnvelopesAsync(
            EncryptedContentType.LibraryRequestMessage,
            resourceIds,
            crewId: crewId,
            cancellationToken: cancellationToken);
        var envelopeById = envelopes.ToDictionary(e => e.ResourceId, StringComparer.Ordinal);

        foreach (var item in items)
        {
            if (!messagesByRequest.TryGetValue(item.RequestId, out var messages) || messages.Count == 0)
            {
                continue;
            }

            item.RecentMessages = messages
                .Select(message =>
                {
                    envelopeById.TryGetValue(message.Id.ToString(), out var envelope);
                    return LibraryMapper.MapRequestMessage(message, envelope);
                })
                .ToList();
        }
    }
}
