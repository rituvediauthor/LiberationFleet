using LiberationFleet.Server.Application.Features.SeaMonsters;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Common.Interfaces.Persistence;

public interface ISeaMonsterRepository
{
    Task<IReadOnlyList<SeaMonster>> ListForUserAsync(int userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SeaMonster>> ListActiveForCrewAsync(int crewId, CancellationToken cancellationToken = default);

    Task<SeaMonster?> GetTrackedAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ActivePriorityTakenAsync(
        int userId,
        SeaMonsterKind kind,
        int priority,
        int? exceptMonsterId,
        CancellationToken cancellationToken = default);

    Task<int> NextActivePriorityAsync(int userId, SeaMonsterKind kind, CancellationToken cancellationToken = default);

    Task AddAsync(SeaMonster monster, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SeaMonsterAttackDto>> ListAttacksForGiftAsync(
        int giftId,
        CancellationToken cancellationToken = default);

    Task<decimal> SumAttackAmountsAsync(int giftId, CancellationToken cancellationToken = default);

    Task<bool> AttackExistsAsync(int giftId, int monsterId, CancellationToken cancellationToken = default);

    Task AddAttackAsync(SeaMonsterAttack attack, CancellationToken cancellationToken = default);

    Task<SeaMonster?> LowestPriorityActiveAsync(int userId, CancellationToken cancellationToken = default);

    Task<CrewMonsterWealth> WealthForCrewAsync(int crewId, CancellationToken cancellationToken = default);

    Task<CrewMonsterWealth> WealthForUserAsync(int userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<int>> ActiveMonsterIdsAsync(int userId, CancellationToken cancellationToken = default);
}
