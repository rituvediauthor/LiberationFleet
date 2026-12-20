using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

/// <summary>
/// One-shot migration of open EmergencyRequest rows into emergency Sea Monsters.
/// Idempotent: cancelled/fulfilled requests are skipped.
/// </summary>
public static class ConvertOpenEmergenciesToSeaMonsters
{
    public static async Task ConvertCrewAsync(
        int crewId,
        IEmergencyRequestRepository emergencies,
        ISeaMonsterRepository seaMonsters,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken = default)
    {
        var open = await emergencies.GetOpenByCrewIdAsync(crewId, cancellationToken);
        if (open.Count == 0)
        {
            return;
        }

        var changed = false;
        foreach (var request in open)
        {
            var remaining = request.AmountNeeded - request.AmountReceived;
            if (remaining < 0)
            {
                remaining = 0;
            }

            if (remaining > 0)
            {
                var priority = await seaMonsters.NextActivePriorityAsync(request.RequesterUserId, SeaMonsterKind.SeaMonster, cancellationToken);
                var name = TruncateName(request.Purpose);
                var monster = new SeaMonster
                {
                    UserId = request.RequesterUserId,
                    Name = name,
                    Description = request.Purpose.Trim(),
                    AmountNeeded = remaining,
                    AmountRemaining = remaining,
                    MonthlyLootAmount = null,
                    MinimumMonthlyPayment = null,
                    IsEmergency = true,
                    Priority = priority,
                    CreatedAt = DateTime.UtcNow
                };
                await seaMonsters.AddAsync(monster, cancellationToken);
            }

            request.Status = remaining > 0
                ? EmergencyRequestStatus.Cancelled
                : EmergencyRequestStatus.Fulfilled;
            changed = true;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private static string TruncateName(string purpose)
    {
        var trimmed = (purpose ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return "Emergency hurdle";
        }

        const int max = 200;
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
