using System.Text.Json;
using System.Text.Json.Nodes;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

public record ListSeaMonstersQuery : IRequest<SeaMonsterListResponse>;

public class ListSeaMonstersQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    IEmergencyRequestRepository emergencies,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<ListSeaMonstersQuery, SeaMonsterListResponse>
{
    public async Task<SeaMonsterListResponse> Handle(ListSeaMonstersQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new SeaMonsterListResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is not null)
        {
            await ConvertOpenEmergenciesToSeaMonsters.ConvertCrewAsync(
                membership.CrewId,
                emergencies,
                seaMonsters,
                unitOfWork,
                cancellationToken);
        }

        var items = SeaMonsterMapper.InListOrder(
            await seaMonsters.ListForUserAsync(currentUser.UserId.Value, cancellationToken));
        await SeaMonsterEncryption.AttachAsync(crypto, items, currentUser.UserId.Value, membership?.CrewId, cancellationToken);
        return new SeaMonsterListResponse
        {
            Success = true,
            Message = "Monsters loaded.",
            Items = items,
            CrewId = membership?.CrewId
        };
    }
}

public record ListCrewSeaMonstersQuery(bool ActiveOnly = true) : IRequest<SeaMonsterListResponse>;

public class ListCrewSeaMonstersQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    IEmergencyRequestRepository emergencies,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<ListCrewSeaMonstersQuery, SeaMonsterListResponse>
{
    public async Task<SeaMonsterListResponse> Handle(ListCrewSeaMonstersQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new SeaMonsterListResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new SeaMonsterListResponse { Success = false, Message = "You are not in a crew." };
        }

        await ConvertOpenEmergenciesToSeaMonsters.ConvertCrewAsync(
            membership.CrewId,
            emergencies,
            seaMonsters,
            unitOfWork,
            cancellationToken);

        var monsters = await seaMonsters.ListActiveForCrewAsync(membership.CrewId, cancellationToken);
        if (!request.ActiveOnly)
        {
            // Active list is the only crew-wide list for now; vanquished stay personal.
        }

        var items = SeaMonsterTargeting.RankUnlimited(monsters)
            .Select(m => SeaMonsterMapper.ToDto(m))
            .ToList();
        await SeaMonsterEncryption.AttachAsync(crypto, items, currentUser.UserId.Value, membership.CrewId, cancellationToken);
        return new SeaMonsterListResponse
        {
            Success = true,
            Message = "Crew monsters loaded.",
            Items = items,
            CrewId = membership.CrewId
        };
    }
}

public record FindSeaMonsterTargetsQuery(decimal Amount) : IRequest<SeaMonsterListResponse>;

public class FindSeaMonsterTargetsQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    IEmergencyRequestRepository emergencies,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<FindSeaMonsterTargetsQuery, SeaMonsterListResponse>
{
    public async Task<SeaMonsterListResponse> Handle(FindSeaMonsterTargetsQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new SeaMonsterListResponse { Success = false, Message = "Unauthorized." };
        }

        var moneyError = SeaMonsterMath.MoneyError(request.Amount, "Amount");
        if (request.Amount <= 0 || moneyError != null)
        {
            return new SeaMonsterListResponse { Success = false, Message = moneyError ?? "Amount must be greater than 0." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new SeaMonsterListResponse { Success = false, Message = "You are not in a crew." };
        }

        await ConvertOpenEmergenciesToSeaMonsters.ConvertCrewAsync(
            membership.CrewId,
            emergencies,
            seaMonsters,
            unitOfWork,
            cancellationToken);

        var monsters = await seaMonsters.ListActiveForCrewAsync(membership.CrewId, cancellationToken);
        var ranked = SeaMonsterTargeting.RankAndCover(monsters, request.Amount)
            .Select(m => SeaMonsterMapper.ToDto(m))
            .ToList();
        await SeaMonsterEncryption.AttachAsync(crypto, ranked, currentUser.UserId.Value, membership.CrewId, cancellationToken);

        return new SeaMonsterListResponse
        {
            Success = true,
            Message = ranked.Count == 0 ? "No active monsters or treasure maps found." : "Targets found.",
            Items = ranked,
            CrewId = membership.CrewId
        };
    }
}

public record CreateSeaMonsterCommand(CreateSeaMonsterRequest Body) : IRequest<SeaMonsterResponse>;

public class CreateSeaMonsterCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateSeaMonsterCommand, SeaMonsterResponse>
{
    public async Task<SeaMonsterResponse> Handle(CreateSeaMonsterCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return Fail("Unauthorized.");
        }

        var body = request.Body;
        if (!Enum.IsDefined(body.Kind))
        {
            return Fail("Kind is invalid.");
        }

        var isTreasureMap = body.Kind == SeaMonsterKind.TreasureMap;
        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        var encryptionError = SeaMonsterEncryption.Validate(body.Encrypted, membership?.CrewId);
        if (encryptionError != null)
        {
            return Fail(encryptionError);
        }

        var neededError = SeaMonsterValidation.ValidateAmountNeeded(body.AmountNeeded);
        if (neededError != null)
        {
            return Fail(neededError);
        }

        var minimum = SeaMonsterValidation.NormalizeMinimum(
            isTreasureMap ? null : body.MinimumMonthlyPayment,
            out var minimumError);
        if (minimumError != null)
        {
            return Fail(minimumError);
        }

        var loot = SeaMonsterValidation.NormalizeLoot(body.MonthlyLootAmount, out var lootError);
        if (lootError != null)
        {
            return Fail(lootError);
        }

        var userId = currentUser.UserId.Value;
        int priority;
        if (body.Priority is int requestedPriority)
        {
            if (requestedPriority <= 0)
            {
                return Fail("Priority must be an integer greater than 0.");
            }

            if (await seaMonsters.ActivePriorityTakenAsync(userId, body.Kind, requestedPriority, null, cancellationToken))
            {
                return Fail("A duplicate priority is refused.");
            }

            priority = requestedPriority;
        }
        else
        {
            priority = await seaMonsters.NextActivePriorityAsync(userId, body.Kind, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var monster = new SeaMonster
        {
            UserId = userId,
            Kind = body.Kind,
            HasEncryptedContent = true,
            AmountNeeded = body.AmountNeeded,
            AmountRemaining = body.AmountNeeded,
            MinimumMonthlyPayment = minimum,
            MonthlyLootAmount = loot,
            IsEmergency = body.IsEmergency,
            Priority = priority,
            CreatedAt = now
        };
        await seaMonsters.AddAsync(monster, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await SeaMonsterEncryption.StoreAsync(crypto, monster, body.Encrypted!, membership?.CrewId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = SeaMonsterMapper.ToDto(monster);
        await SeaMonsterEncryption.AttachAsync(crypto, [dto], userId, membership?.CrewId, cancellationToken);
        return new SeaMonsterResponse
        {
            Success = true,
            Message = isTreasureMap ? "Treasure map charted." : "Monster created.",
            Monster = dto
        };
    }

    private static SeaMonsterResponse Fail(string message) =>
        new() { Success = false, Message = message };
}

public record UpdateSeaMonsterCommand(int Id, JsonObject Body) : IRequest<SeaMonsterResponse>;

public class UpdateSeaMonsterCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateSeaMonsterCommand, SeaMonsterResponse>
{
    public async Task<SeaMonsterResponse> Handle(UpdateSeaMonsterCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return Fail("Unauthorized.");
        }

        var monster = await seaMonsters.GetTrackedAsync(request.Id, cancellationToken);
        if (monster == null || monster.UserId != currentUser.UserId.Value)
        {
            return Fail("Monster not found.");
        }

        var body = request.Body;
        if (body is null)
        {
            return Fail("Request body is required.");
        }

        if (TryRead(body, "name", out _) || TryRead(body, "description", out _))
        {
            return Fail("Name and description must be sent encrypted.");
        }

        // Re-encrypting (legacy plaintext migration or crew change) is allowed after vanquishing.
        var encryptionOnly = body.Count == 1 && TryRead(body, "encrypted", out _);
        if (monster.IsVanquished && !encryptionOnly)
        {
            return Fail(monster.Kind == SeaMonsterKind.TreasureMap
                ? "A claimed treasure map cannot be edited."
                : "A vanquished monster cannot be edited.");
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(monster.UserId, cancellationToken);
        SeaMonsterEncryptedContentRequest? encrypted = null;
        if (TryRead(body, "encrypted", out var encryptedNode))
        {
            try
            {
                encrypted = encryptedNode?.Deserialize<SeaMonsterEncryptedContentRequest>(JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return Fail("Encrypted content is invalid.");
            }

            var encryptionError = SeaMonsterEncryption.Validate(encrypted, membership?.CrewId);
            if (encryptionError != null)
            {
                return Fail(encryptionError);
            }
        }

        decimal? nextNeeded = null;
        if (TryRead(body, "amountNeeded", out var neededNode))
        {
            if (!TryDecimal(neededNode, out var needed))
            {
                return Fail("Amount needed must be greater than 0.");
            }

            var neededError = SeaMonsterValidation.ValidateAmountNeeded(needed);
            if (neededError != null)
            {
                return Fail(neededError);
            }

            nextNeeded = needed;
        }

        decimal? nextRemaining = null;
        if (TryRead(body, "amountRemaining", out var remainingNode))
        {
            if (!TryDecimal(remainingNode, out var remaining))
            {
                return Fail("Amount remaining must be from 0 through amount needed.");
            }

            var moneyError = SeaMonsterMath.MoneyError(remaining, "Amount remaining");
            if (moneyError != null)
            {
                return Fail(moneyError);
            }

            if (remaining < 0)
            {
                return Fail("Amount remaining must be from 0 through amount needed.");
            }

            nextRemaining = remaining;
        }

        var neededValue = nextNeeded ?? monster.AmountNeeded;
        var remainingValue = nextRemaining ?? monster.AmountRemaining;
        if (remainingValue < 0 || remainingValue > neededValue)
        {
            return Fail("Amount remaining must be from 0 through amount needed.");
        }

        if (TryRead(body, "priority", out var priorityNode))
        {
            if (!TryInt(priorityNode, out var priority) || priority <= 0)
            {
                return Fail("Priority must be an integer greater than 0.");
            }

            if (priority != monster.Priority
                && await seaMonsters.ActivePriorityTakenAsync(monster.UserId, monster.Kind, priority, monster.Id, cancellationToken))
            {
                return Fail("A duplicate priority is refused.");
            }

            monster.Priority = priority;
        }

        if (TryRead(body, "minimumMonthlyPayment", out var minimumNode))
        {
            if (monster.Kind == SeaMonsterKind.TreasureMap)
            {
                monster.MinimumMonthlyPayment = null;
            }
            else if (minimumNode == null || minimumNode.GetValueKind() == JsonValueKind.Null)
            {
                monster.MinimumMonthlyPayment = null;
            }
            else if (!TryDecimal(minimumNode, out var minimum))
            {
                return Fail("Minimum monthly payment cannot be negative.");
            }
            else
            {
                var normalized = SeaMonsterValidation.NormalizeMinimum(minimum, out var minimumError);
                if (minimumError != null)
                {
                    return Fail(minimumError);
                }

                monster.MinimumMonthlyPayment = normalized;
            }
        }

        if (TryRead(body, "monthlyLootAmount", out var lootNode))
        {
            if (lootNode == null || lootNode.GetValueKind() == JsonValueKind.Null)
            {
                monster.MonthlyLootAmount = null;
            }
            else if (!TryDecimal(lootNode, out var loot))
            {
                return Fail("Monthly loot amount cannot be negative.");
            }
            else
            {
                var normalized = SeaMonsterValidation.NormalizeLoot(loot, out var lootError);
                if (lootError != null)
                {
                    return Fail(lootError);
                }

                monster.MonthlyLootAmount = normalized;
            }
        }

        if (TryRead(body, "isEmergency", out var emergencyNode))
        {
            if (emergencyNode == null || emergencyNode.GetValueKind() == JsonValueKind.Null)
            {
                monster.IsEmergency = false;
            }
            else if (emergencyNode.GetValueKind() == JsonValueKind.True)
            {
                monster.IsEmergency = true;
            }
            else if (emergencyNode.GetValueKind() == JsonValueKind.False)
            {
                monster.IsEmergency = false;
            }
            else
            {
                return Fail("Is emergency must be true or false.");
            }
        }

        monster.AmountNeeded = neededValue;
        monster.AmountRemaining = remainingValue;
        if (monster.AmountRemaining == 0 && !monster.IsVanquished)
        {
            SeaMonsterMath.Vanquish(monster, DateTime.UtcNow);
        }

        if (encrypted != null)
        {
            await SeaMonsterEncryption.StoreAsync(crypto, monster, encrypted, membership?.CrewId, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var dto = SeaMonsterMapper.ToDto(monster);
        await SeaMonsterEncryption.AttachAsync(crypto, [dto], monster.UserId, membership?.CrewId, cancellationToken);
        return new SeaMonsterResponse
        {
            Success = true,
            Message = $"{SeaMonsterMapper.Noun(monster.Kind)} updated.",
            Monster = dto
        };
    }

    private static bool TryRead(JsonObject body, string camel, out JsonNode? node)
    {
        if (body.TryGetPropertyValue(camel, out node))
        {
            return true;
        }

        var pascal = char.ToUpperInvariant(camel[0]) + camel[1..];
        return body.TryGetPropertyValue(pascal, out node);
    }

    private static bool TryDecimal(JsonNode? node, out decimal value)
    {
        value = 0;
        if (node is not JsonValue json)
        {
            return false;
        }

        if (json.TryGetValue<decimal>(out value))
        {
            return true;
        }

        if (json.TryGetValue<int>(out var whole))
        {
            value = whole;
            return true;
        }

        if (json.TryGetValue<long>(out var bigger))
        {
            value = bigger;
            return true;
        }

        return json.TryGetValue<double>(out var number) && decimal.TryParse(
            number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);
    }

    private static bool TryInt(JsonNode? node, out int value)
    {
        value = 0;
        if (!TryDecimal(node, out var number) || number != decimal.Truncate(number))
        {
            return false;
        }

        if (number is < int.MinValue or > int.MaxValue)
        {
            return false;
        }

        value = (int)number;
        return true;
    }

    private static SeaMonsterResponse Fail(string message) =>
        new() { Success = false, Message = message };
}

public record AttackSeaMonsterCommand(int MonsterId, decimal Amount, int? CrewPaymentPlatformId)
    : IRequest<SeaMonsterAttackResponse>;

public class AttackSeaMonsterCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ISeaMonsterRepository seaMonsters,
    IGiftRepository gifts,
    ICrewPaymentPlatformRepository crewPaymentPlatformRepository,
    ICryptoRepository crypto,
    IUnitOfWork unitOfWork) : IRequestHandler<AttackSeaMonsterCommand, SeaMonsterAttackResponse>
{
    public async Task<SeaMonsterAttackResponse> Handle(AttackSeaMonsterCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return Fail("Unauthorized.");
        }

        var attackerId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(attackerId, cancellationToken);
        if (membership is null)
        {
            return Fail("You are not in a crew.");
        }

        var moneyError = SeaMonsterMath.MoneyError(request.Amount, "Amount");
        if (request.Amount <= 0 || moneyError != null)
        {
            return Fail(moneyError ?? "Amount must be greater than 0.");
        }

        var monster = await seaMonsters.GetTrackedAsync(request.MonsterId, cancellationToken);
        if (monster == null || monster.IsVanquished)
        {
            return Fail("Attack was rejected.");
        }

        var ownerInCrew = await membershipRepository.IsUserInCrewAsync(monster.UserId, membership.CrewId, cancellationToken);
        if (!ownerInCrew)
        {
            return Fail("Attack was rejected.");
        }

        var isTreasureMap = monster.Kind == SeaMonsterKind.TreasureMap;
        if (request.Amount > monster.AmountRemaining)
        {
            return Fail(isTreasureMap
                ? "Voyage amount cannot exceed what the treasure map still needs."
                : "Attack amount cannot exceed the monster's remaining health.");
        }

        var isSelfAttack = monster.UserId == attackerId;
        if (!isSelfAttack)
        {
            if (!request.CrewPaymentPlatformId.HasValue)
            {
                return Fail(isTreasureMap
                    ? "A payment platform is required to voyage toward another crewmate's treasure map."
                    : "A payment platform is required to attack another crewmate's monster.");
            }

            if (!await crewPaymentPlatformRepository.ExistsForCrewAsync(
                    membership.CrewId,
                    request.CrewPaymentPlatformId.Value,
                    cancellationToken))
            {
                return Fail("Invalid payment platform.");
            }
        }

        var gift = new Gift
        {
            CrewId = membership.CrewId,
            GiverUserId = attackerId,
            RecipientUserId = monster.UserId,
            Type = GiftType.Direct,
            Amount = request.Amount,
            CrewPaymentPlatformId = isSelfAttack ? null : request.CrewPaymentPlatformId,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Other,
            CountsTowardReception = !isSelfAttack,
            CountsTowardContribution = !isSelfAttack,
            CountsTowardGivingCapacity = false,
            VerificationStatus = isSelfAttack
                ? GiftVerificationStatus.Verified
                : GiftVerificationStatus.Pending,
            VerifiedByUserId = isSelfAttack ? attackerId : null,
            CreatedAt = DateTime.UtcNow
        };

        await gifts.AddAsync(gift, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        monster.AmountRemaining -= request.Amount;
        if (monster.AmountRemaining == 0)
        {
            SeaMonsterMath.Vanquish(monster, DateTime.UtcNow);
        }

        var attack = new SeaMonsterAttack
        {
            GiftId = gift.Id,
            MonsterId = monster.Id,
            Amount = request.Amount,
            CreatedAt = DateTime.UtcNow
        };
        await seaMonsters.AddAttackAsync(attack, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var monsterDto = SeaMonsterMapper.ToDto(monster);
        await SeaMonsterEncryption.AttachAsync(crypto, [monsterDto], attackerId, membership.CrewId, cancellationToken);
        return new SeaMonsterAttackResponse
        {
            Success = true,
            Message = isSelfAttack ? "Progress recorded." : isTreasureMap ? "Voyage recorded." : "Monster attacked.",
            Monster = monsterDto,
            GiftId = gift.Id,
            Attack = new SeaMonsterAttackDto
            {
                MonsterId = monster.Id,
                Kind = monster.Kind,
                Name = monsterDto.Name,
                EncryptedContent = monsterDto.EncryptedContent,
                Amount = attack.Amount
            }
        };
    }

    private static SeaMonsterAttackResponse Fail(string message) =>
        new() { Success = false, Message = message };
}

file static class SeaMonsterValidation
{
    public static string? ValidateAmountNeeded(decimal amountNeeded)
    {
        var moneyError = SeaMonsterMath.MoneyError(amountNeeded, "Amount needed");
        if (moneyError != null)
        {
            return moneyError;
        }

        if (amountNeeded <= 0)
        {
            return "Amount needed must be greater than 0.";
        }

        return null;
    }

    public static decimal? NormalizeMinimum(decimal? minimum, out string? error)
    {
        error = null;
        if (minimum is null or 0)
        {
            return null;
        }

        if (minimum < 0)
        {
            error = "Minimum monthly payment cannot be negative.";
            return null;
        }

        var moneyError = SeaMonsterMath.MoneyError(minimum.Value, "Minimum monthly payment");
        if (moneyError != null)
        {
            error = moneyError;
            return null;
        }

        return minimum;
    }

    public static decimal? NormalizeLoot(decimal? loot, out string? error)
    {
        error = null;
        if (loot is null or 0)
        {
            return null;
        }

        if (loot < 0)
        {
            error = "Monthly loot amount cannot be negative.";
            return null;
        }

        var moneyError = SeaMonsterMath.MoneyError(loot.Value, "Monthly loot amount");
        if (moneyError != null)
        {
            error = moneyError;
            return null;
        }

        return loot;
    }
}
