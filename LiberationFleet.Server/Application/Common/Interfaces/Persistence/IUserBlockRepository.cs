using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Common.Interfaces.Persistence;

public interface IUserBlockRepository
{
    Task<bool> IsBlockedAsync(int blockerUserId, int blockedUserId, CancellationToken cancellationToken = default);
    Task<UserBlock?> GetBlockAsync(int blockerUserId, int blockedUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<int>> GetBlockedUserIdsAsync(int blockerUserId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Users this person blocked, and users who blocked this person, in one query.
    /// </summary>
    Task<(IReadOnlySet<int> BlockedByUser, IReadOnlySet<int> BlockingUser)> GetBlockSetsForUserAsync(
        int userId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlySet<int>> GetHiddenUserIdsForViewerAsync(int viewerUserId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Same as <see cref="GetHiddenUserIdsForViewerAsync"/> minus the viewer's anonymous-source blocks,
    /// for lists sent to the client (diffing them would identify anonymous authors).
    /// </summary>
    Task<IReadOnlySet<int>> GetClientVisibleHiddenUserIdsAsync(int viewerUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserBlock>> GetBlocksByBlockerWithUsersAsync(int blockerUserId, CancellationToken cancellationToken = default);
    Task AddAsync(UserBlock block, CancellationToken cancellationToken = default);
    /// <summary>Removes a named block only; anonymous-source blocks are removed by id so the blocker never addresses them by user.</summary>
    Task<bool> RemoveAsync(int blockerUserId, int blockedUserId, CancellationToken cancellationToken = default);
    Task<bool> RemoveByIdAsync(int blockerUserId, int blockId, CancellationToken cancellationToken = default);
}
