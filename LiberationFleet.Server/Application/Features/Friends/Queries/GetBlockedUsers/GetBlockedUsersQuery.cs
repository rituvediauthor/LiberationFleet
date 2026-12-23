using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Friends.Contracts;
using MediatR;
using LiberationFleet.Server.Application.Common;

namespace LiberationFleet.Server.Application.Features.Friends.Queries.GetBlockedUsers;

public record GetBlockedUsersQuery : IRequest<BlockedUserListResponse>;

public class GetBlockedUsersQueryHandler(
    ICurrentUserService currentUser,
    IUserBlockRepository blockRepository) : IRequestHandler<GetBlockedUsersQuery, BlockedUserListResponse>
{
    public async Task<BlockedUserListResponse> Handle(GetBlockedUsersQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new BlockedUserListResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var blocks = await blockRepository.GetBlocksByBlockerWithUsersAsync(userId, cancellationToken);
        var items = blocks
            .Where(b => b.Blocked is not null)
            .Select(b => new BlockedUserListItemDto
            {
                BlockId = b.Id,
                UserId = b.IsAnonymousSource ? 0 : b.BlockedUserId,
                Username = b.IsAnonymousSource ? "Anonymous author" : UserDisplay.Name(b.Blocked),
                IsAnonymous = b.IsAnonymousSource,
                BlockedAt = b.CreatedAt
            })
            .OrderBy(i => i.IsAnonymous)
            .ThenBy(i => i.Username, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new BlockedUserListResponse
        {
            Success = true,
            Message = "Blocked users loaded.",
            Items = items
        };
    }
}
