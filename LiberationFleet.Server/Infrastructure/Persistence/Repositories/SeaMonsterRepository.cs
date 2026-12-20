using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.SeaMonsters;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LiberationFleet.Server.Infrastructure.Persistence.Repositories;

public class SeaMonsterRepository : ISeaMonsterRepository
{
    private readonly ApplicationDbContext _context;

    public SeaMonsterRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<SeaMonster>> ListForUserAsync(int userId, CancellationToken cancellationToken = default) =>
        await _context.SeaMonsters.AsNoTracking().Where(m => m.UserId == userId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SeaMonster>> ListActiveForCrewAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var memberIds = _context.CrewMemberships
            .Where(m => m.CrewId == crewId && m.LeftAt == null && !m.IsBanned)
            .Select(m => m.UserId);

        return await _context.SeaMonsters
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => memberIds.Contains(m.UserId) && !m.IsVanquished)
            .ToListAsync(cancellationToken);
    }

    public Task<SeaMonster?> GetTrackedAsync(int id, CancellationToken cancellationToken = default) =>
        _context.SeaMonsters.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<bool> ActivePriorityTakenAsync(
        int userId,
        SeaMonsterKind kind,
        int priority,
        int? exceptMonsterId,
        CancellationToken cancellationToken = default) =>
        _context.SeaMonsters.AnyAsync(
            m => m.UserId == userId
                && m.Kind == kind
                && !m.IsVanquished
                && m.Priority == priority
                && (exceptMonsterId == null || m.Id != exceptMonsterId),
            cancellationToken);

    public async Task<int> NextActivePriorityAsync(
        int userId,
        SeaMonsterKind kind,
        CancellationToken cancellationToken = default)
    {
        var max = await _context.SeaMonsters
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.Kind == kind && !m.IsVanquished)
            .Select(m => (int?)m.Priority)
            .MaxAsync(cancellationToken);
        return (max ?? 0) + 1;
    }

    public async Task AddAsync(SeaMonster monster, CancellationToken cancellationToken = default) =>
        await _context.SeaMonsters.AddAsync(monster, cancellationToken);

    public async Task<IReadOnlyList<SeaMonsterAttackDto>> ListAttacksForGiftAsync(
        int giftId,
        CancellationToken cancellationToken = default) =>
        await _context.SeaMonsterAttacks
            .AsNoTracking()
            .Where(a => a.GiftId == giftId)
            .OrderBy(a => a.Id)
            .Select(a => new SeaMonsterAttackDto
            {
                MonsterId = a.MonsterId,
                Kind = a.Monster.Kind,
                Name = a.Monster.HasEncryptedContent ? string.Empty : a.Monster.Name,
                Amount = a.Amount
            })
            .ToListAsync(cancellationToken);

    public async Task<decimal> SumAttackAmountsAsync(int giftId, CancellationToken cancellationToken = default) =>
        await _context.SeaMonsterAttacks.Where(a => a.GiftId == giftId).SumAsync(a => (decimal?)a.Amount, cancellationToken) ?? 0m;

    public Task<bool> AttackExistsAsync(int giftId, int monsterId, CancellationToken cancellationToken = default) =>
        _context.SeaMonsterAttacks.AnyAsync(a => a.GiftId == giftId && a.MonsterId == monsterId, cancellationToken);

    public async Task AddAttackAsync(SeaMonsterAttack attack, CancellationToken cancellationToken = default) =>
        await _context.SeaMonsterAttacks.AddAsync(attack, cancellationToken);

    public Task<SeaMonster?> LowestPriorityActiveAsync(int userId, CancellationToken cancellationToken = default) =>
        _context.SeaMonsters
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsVanquished)
            .OrderBy(m => m.Priority)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<int>> ActiveMonsterIdsAsync(int userId, CancellationToken cancellationToken = default) =>
        await _context.SeaMonsters
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsVanquished)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

    public async Task<CrewMonsterWealth> WealthForCrewAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var memberIds = _context.CrewMemberships
            .Where(m => m.CrewId == crewId && m.LeftAt == null && !m.IsBanned)
            .Select(m => m.UserId);

        var monsters = await _context.SeaMonsters
            .AsNoTracking()
            .Where(m => memberIds.Contains(m.UserId) && m.Kind == SeaMonsterKind.SeaMonster)
            .Select(m => new { m.IsVanquished, m.MonthlyLootAmount })
            .ToListAsync(cancellationToken);

        return Summarize(monsters.Select(m => new MonsterWealthRow(m.IsVanquished, m.MonthlyLootAmount)));
    }

    public async Task<CrewMonsterWealth> WealthForUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var monsters = await _context.SeaMonsters
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.Kind == SeaMonsterKind.SeaMonster)
            .Select(m => new { m.IsVanquished, m.MonthlyLootAmount })
            .ToListAsync(cancellationToken);

        return Summarize(monsters.Select(m => new MonsterWealthRow(m.IsVanquished, m.MonthlyLootAmount)));
    }

    private static CrewMonsterWealth Summarize(IEnumerable<MonsterWealthRow> monsters)
    {
        var active = monsters.Where(m => !m.IsVanquished).ToList();
        var vanquished = monsters.Where(m => m.IsVanquished).ToList();
        return new CrewMonsterWealth(
            active.Count,
            active.Sum(m => m.MonthlyLootAmount ?? 0m),
            vanquished.Count,
            vanquished.Sum(m => m.MonthlyLootAmount ?? 0m));
    }

    private sealed record MonsterWealthRow(bool IsVanquished, decimal? MonthlyLootAmount);
}
