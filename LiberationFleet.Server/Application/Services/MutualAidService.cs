using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.EmergencyRequests;
using LiberationFleet.Server.Application.Features.Gifts;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Services;

public partial class MutualAidService(
    IMutualAidRepository mutualAidRepository,
    ICrewMembershipRepository membershipRepository,
    IGiftRepository giftRepository,
    IEmergencyRequestRepository emergencyRequestRepository,
    EmergencyReconciliationService emergencyReconciliationService,
    NotificationService notificationService,
    UserPaymentPlatformPortabilityService paymentPlatformPortability,
    IUnitOfWork unitOfWork) : IMutualAidService, IMutualAidDevService
{
    public async Task<SeasonStatusDto> GetSeasonStatusAsync(int userId, CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new SeasonStatusDto();
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null)
        {
            return new SeasonStatusDto();
        }

        // Status reads must stay cheap: cycle/threshold maintenance belongs on
        // reception / next-aid / gift-record paths, not every status poll or nav gate.
        // Season start is proposal-gated (not auto-started from ready count).

        var readyCount = await mutualAidRepository.CountSeasonReadyMembersAsync(crew.Id, cancellationToken);

        return new SeasonStatusDto
        {
            SeasonStarted = crew.SeasonStarted,
            UserInSeason = membership.IsInSeason,
            UserSeasonReady = membership.IsSeasonReady,
            ReadyCount = readyCount,
            CanStartSeason = !crew.SeasonStarted && readyCount >= 3,
            EstimatedMonthlyContribution = membership.EstimatedMonthlyContribution
        };
    }

    public async Task<IReadOnlyList<ReceptionOrderEntryDto>> GetReceptionOrderAsync(
        int userId,
        int limit = 30,
        bool requireGiverInSeason = true,
        bool excludeSelfAsRecipient = true,
        bool forRecordGift = false,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return Array.Empty<ReceptionOrderEntryDto>();
        }

        if (requireGiverInSeason && !membership.IsInSeason)
        {
            return Array.Empty<ReceptionOrderEntryDto>();
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return Array.Empty<ReceptionOrderEntryDto>();
        }

        var entries = await BuildReceptionOrderForCrewAsync(
            crew,
            userId,
            excludeSelfAsRecipient,
            forRecordGift,
            additionalMembersForMiddlemen: null,
            maxEntries: limit,
            cancellationToken);

        return entries.Take(limit).ToList();
    }

    public async Task<IReadOnlyList<ReceptionOrderEntryDto>> GetReceptionOrderForCrewAsGiverAsync(
        int targetCrewId,
        int giverUserId,
        bool forRecordGift = false,
        bool excludeSelfAsRecipient = true,
        IReadOnlyList<CrewMemberPlatforms>? additionalMembersForMiddlemen = null,
        int? maxEntries = null,
        CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(targetCrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return Array.Empty<ReceptionOrderEntryDto>();
        }

        return await BuildReceptionOrderForCrewAsync(
            crew,
            giverUserId,
            excludeSelfAsRecipient,
            forRecordGift,
            additionalMembersForMiddlemen,
            maxEntries,
            cancellationToken);
    }

    private async Task<IReadOnlyList<ReceptionOrderEntryDto>> BuildReceptionOrderForCrewAsync(
        Crew crew,
        int giverUserId,
        bool excludeSelfAsRecipient,
        bool forRecordGift,
        IReadOnlyList<CrewMemberPlatforms>? additionalMembersForMiddlemen,
        int? maxEntries,
        CancellationToken cancellationToken)
    {
        await TryCreateCurrentMonthThresholdsAsync(crew, cancellationToken);

        var allMembers = await mutualAidRepository.GetActiveMembersWithUsersAsync(crew.Id, cancellationToken);
        var activeMemberIds = allMembers.Select(m => m.UserId).ToHashSet();
        var memberPlatforms = allMembers.Select(CrewPaymentPlatformService.MapCrewMemberPlatforms).ToList();

        var middlemanPool = BuildMiddlemanPool(memberPlatforms, additionalMembersForMiddlemen);
        var giverPlatforms = await ResolveGiverPlatformIdsAsync(
            giverUserId,
            memberPlatforms,
            middlemanPool,
            cancellationToken);

        // FindMiddlemen requires the giver in the members list.
        if (!middlemanPool.Any(m => m.UserId == giverUserId))
        {
            var giverMember = await ResolveGiverMemberPlatformsAsync(giverUserId, cancellationToken);
            if (giverMember is not null)
            {
                middlemanPool.Add(giverMember);
            }
        }

        var entries = new List<ReceptionOrderEntryDto>();

        var pendingCredits = await giftRepository.GetPendingReceptionCreditsAsync(
            crew.Id,
            crew.CurrentSeasonStartDate,
            cancellationToken);
        var pendingByCycleId = new Dictionary<int, decimal>();
        var pendingThresholdByThresholdId = new Dictionary<int, decimal>();
        var pendingUnscopedThresholdByUserId = new Dictionary<int, decimal>();
        var pendingCycleByUserId = new Dictionary<int, decimal>();
        var pendingRepresentativeByUserId = new Dictionary<int, decimal>();
        foreach (var credit in pendingCredits)
        {
            if (credit.IsSurvivalThreshold)
            {
                if (credit.MonthlySurvivalThresholdId.HasValue)
                {
                    pendingThresholdByThresholdId[credit.MonthlySurvivalThresholdId.Value] =
                        pendingThresholdByThresholdId.GetValueOrDefault(credit.MonthlySurvivalThresholdId.Value)
                        + credit.Amount;
                }
                else
                {
                    pendingUnscopedThresholdByUserId[credit.RecipientUserId] =
                        pendingUnscopedThresholdByUserId.GetValueOrDefault(credit.RecipientUserId) + credit.Amount;
                }

                continue;
            }

            if (credit.IsRepresentativeGift)
            {
                pendingRepresentativeByUserId[credit.RecipientUserId] =
                    pendingRepresentativeByUserId.GetValueOrDefault(credit.RecipientUserId) + credit.Amount;
                continue;
            }

            if (credit.SeasonCycleId.HasValue)
            {
                pendingByCycleId[credit.SeasonCycleId.Value] =
                    pendingByCycleId.GetValueOrDefault(credit.SeasonCycleId.Value) + credit.Amount;
            }
            else
            {
                pendingCycleByUserId[credit.RecipientUserId] =
                    pendingCycleByUserId.GetValueOrDefault(credit.RecipientUserId) + credit.Amount;
            }
        }

        if (AreSurvivalThresholdsEnabled(crew))
        {
            var thresholds = await mutualAidRepository.GetUnsatisfiedThresholdsAsync(crew.Id, cancellationToken);
            var unscopedRemainingByUserId = new Dictionary<int, decimal>(pendingUnscopedThresholdByUserId);
            foreach (var threshold in thresholds.Where(t => activeMemberIds.Contains(t.UserId)))
            {
                var verifiedNeed = threshold.ThresholdAmount - threshold.ReceivedAmount;
                var pending = pendingThresholdByThresholdId.GetValueOrDefault(threshold.Id);
                // Legacy unscoped survival gifts burn down oldest thresholds first.
                var unscopedRemaining = unscopedRemainingByUserId.GetValueOrDefault(threshold.UserId);
                if (unscopedRemaining > 0m && verifiedNeed > pending)
                {
                    var appliedUnscoped = Math.Min(unscopedRemaining, verifiedNeed - pending);
                    pending += appliedUnscoped;
                    unscopedRemainingByUserId[threshold.UserId] = unscopedRemaining - appliedUnscoped;
                }

                var need = Math.Max(0m, verifiedNeed - pending);
                if (need <= 0 && pending <= 0)
                {
                    continue;
                }

                entries.Add(BuildEntry(
                    threshold.UserId,
                    UserDisplay.Name(threshold.User),
                    need,
                    ReceptionEntryType.SurvivalThreshold.ToApiValue(),
                    threshold.Id,
                    null,
                    null,
                    giverUserId,
                    giverPlatforms,
                    middlemanPool,
                    pending,
                    pending > 0,
                    year: threshold.Year,
                    month: threshold.Month));
            }
        }

        var utcNow = DateTime.UtcNow;
        var representativeTermsCleared = false;
        foreach (var member in allMembers)
        {
            if (CrewRoleMapper.ClearExpiredRepresentativeTerm(member, utcNow))
            {
                representativeTermsCleared = true;
            }

            if (!CrewRoleMapper.IsRepresentativeTermActive(member, utcNow))
            {
                continue;
            }

            var pending = pendingRepresentativeByUserId.GetValueOrDefault(member.UserId);
            entries.Add(BuildEntry(
                member.UserId,
                UserDisplay.Name(member.User),
                need: 0m,
                entryType: ReceptionEntryType.Representative.ToApiValue(),
                thresholdId: null,
                cycleUserId: null,
                seasonCycleId: null,
                giverUserId,
                giverPlatforms,
                middlemanPool,
                pending,
                pending > 0,
                isUnlimitedNeed: true));
        }

        if (representativeTermsCleared)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // Record-gift must still load locked cycles even when many survival thresholds
        // would otherwise fill the limit by themselves.
        if (!forRecordGift && maxEntries is int earlyLimit)
        {
            var early = TakePrioritizedEntries(entries, giverUserId, excludeSelfAsRecipient, earlyLimit);
            if (early.Count >= earlyLimit)
            {
                return early;
            }
        }

        var currentSeasonCycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken))
            .Where(c => activeMemberIds.Contains(c.UserId))
            .ToList();
        // Record-gift locks the active unit plus the next unit in global order,
        // which may live on the provisional next season when this season is nearly done.
        var cyclesForOrder = currentSeasonCycles.ToList();
        if (forRecordGift
            && crew.NextSeasonStartDate.HasValue
            && crew.NextSeasonStartDate.Value > crew.CurrentSeasonStartDate.Value)
        {
            var nextSeasonCycles = await mutualAidRepository.GetSeasonCyclesAsync(
                crew.Id,
                crew.NextSeasonStartDate.Value,
                cancellationToken);
            cyclesForOrder.AddRange(nextSeasonCycles.Where(c => activeMemberIds.Contains(c.UserId)));
        }

        var cycles = currentSeasonCycles;
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var seasonParticipants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
        var memberStatus = await BuildFinancialMemberStatusAsync(crew, seasonParticipants, cancellationToken);

        var effectiveMemberCap = GetEffectiveCycleCap(true, crew, capacityContext);
        var effectiveNonMemberCap = GetEffectiveCycleCap(false, crew, capacityContext);

        decimal CapFor(SeasonCycle cycle)
        {
            var isMember = memberStatus.GetValueOrDefault(cycle.UserId, false);
            return EmergencySplitService.ResolveSegmentCap(
                cycle,
                isMember,
                effectiveMemberCap,
                effectiveNonMemberCap);
        }

        bool UserNeedsAid(SeasonCycle cycle) =>
            cycle.User?.InNeedOfAid != false;

        // Incomplete for order/locking is CycleCompleted=false. Catch-up stays on
        // completed cycles via GetCatchUpAmount (virtual entries), not this list.
        var allIncompleteCycles = cyclesForOrder
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.SeasonStartDate)
            .ThenBy(c => c.ReceptionOrderPosition)
            .ToList();

        // Emergency/payback segments stay giftable even when a party opted out of survival aid.
        var incompleteCycles = allIncompleteCycles
            .Where(c => UserNeedsAid(c)
                || c.EmergencyRequestId.HasValue
                || c.EmergencySplitOfferId.HasValue)
            .ToList();

        var units = BuildIncompleteUnits(incompleteCycles, cyclesForOrder);
        var (leader, runnerUp) = FindLockedLeaderAndRunnerUp(cyclesForOrder);
        var lockedUnits = new List<List<SeasonCycle>>();
        var lockedCycleIds = new HashSet<int>();

        void AddLockedUnit(SeasonCycle? anchor)
        {
            if (anchor is null)
            {
                return;
            }

            var unit = units.FirstOrDefault(u => u.Any(c => c.Id == anchor.Id));
            if (unit is null || unit.Any(c => lockedCycleIds.Contains(c.Id)))
            {
                return;
            }

            lockedUnits.Add(unit);
            foreach (var cycle in unit)
            {
                lockedCycleIds.Add(cycle.Id);
            }
        }

        AddLockedUnit(leader);
        AddLockedUnit(runnerUp);

        decimal PendingForCycle(SeasonCycle cycle)
        {
            var pending = pendingByCycleId.GetValueOrDefault(cycle.Id);
            // Unscoped pending gifts apply once to the earliest incomplete cycle for that user.
            var primaryIncomplete = incompleteCycles.FirstOrDefault(c => c.UserId == cycle.UserId);
            if (primaryIncomplete is not null && primaryIncomplete.Id == cycle.Id)
            {
                pending += pendingCycleByUserId.GetValueOrDefault(cycle.UserId);
            }

            return pending;
        }

        void AddCycleEntry(SeasonCycle cycle, string entryType, decimal verifiedNeed, bool keepForPackageContext = false)
        {
            var pending = PendingForCycle(cycle);
            var need = Math.Max(0m, verifiedNeed - pending);
            if (need <= 0 && pending <= 0 && !keepForPackageContext)
            {
                return;
            }

            var username = UserDisplay.Name(
                cycle.User ?? allMembers.FirstOrDefault(m => m.UserId == cycle.UserId)?.User);

            entries.Add(BuildEntry(
                cycle.UserId,
                username,
                need,
                entryType,
                null,
                cycle.UserId,
                cycle.Id,
                giverUserId,
                giverPlatforms,
                middlemanPool,
                pending,
                pending > 0,
                isEmergencyCycle: cycle.EmergencyRequestId.HasValue,
                isPaybackCycle: cycle.EmergencySplitOfferId.HasValue));
        }

        foreach (var unit in lockedUnits)
        {
            foreach (var cycle in unit.OrderBy(c => c.ReceptionOrderPosition))
            {
                AddCycleEntry(cycle, ReceptionEntryType.Cycle.ToApiValue(), CapFor(cycle) - cycle.CycleReceived);
            }

            if (unit.All(IsBoundSegment))
            {
                var completedPartner = FindCompletedIntendedPackagePrimary(unit, cyclesForOrder);
                if (completedPartner is not null
                    && entries.All(e => e.SeasonCycleId != completedPartner.Id))
                {
                    AddCycleEntry(
                        completedPartner,
                        ReceptionEntryType.Cycle.ToApiValue(),
                        CapFor(completedPartner) - completedPartner.CycleReceived,
                        keepForPackageContext: true);
                }
            }
        }

        // Emergency aid and payback segments can sit outside the live locked window after
        // full-cycle splits or a package primary leaving — still show them for record-gift
        // so offerers keep their reception amount and requesters keep emergency aid.
        // When the intended requester primary was completed by the split, also show that
        // cycle as the package "second half" (needs $0) so the payback is not alone.
        if (forRecordGift)
        {
            foreach (var cycle in incompleteCycles
                .Where(c => !lockedCycleIds.Contains(c.Id)
                    && (c.EmergencyRequestId.HasValue || c.EmergencySplitOfferId.HasValue))
                .OrderBy(c => c.SeasonStartDate)
                .ThenBy(c => c.ReceptionOrderPosition))
            {
                AddCycleEntry(cycle, ReceptionEntryType.Cycle.ToApiValue(), CapFor(cycle) - cycle.CycleReceived);
                var completedPartner = FindCompletedIntendedPackagePrimary([cycle], cyclesForOrder);
                if (completedPartner is not null
                    && !lockedCycleIds.Contains(completedPartner.Id)
                    && entries.All(e => e.SeasonCycleId != completedPartner.Id))
                {
                    AddCycleEntry(
                        completedPartner,
                        ReceptionEntryType.Cycle.ToApiValue(),
                        CapFor(completedPartner) - completedPartner.CycleReceived,
                        keepForPackageContext: true);
                }
            }
        }

        foreach (var cycle in cycles
            .Where(c => c.CycleCompleted && UserNeedsAid(c) && !c.UsesSegmentCap && c.CatchUpVisible)
            .OrderBy(c => c.ReceptionOrderPosition))
        {
            var catchUp = Math.Max(0m, cycle.CatchUpCapAtSnapshot - cycle.CycleReceived);
            if (catchUp <= 0 && PendingForCycle(cycle) <= 0)
            {
                continue;
            }

            AddCycleEntry(cycle, ReceptionEntryType.CatchUp.ToApiValue(), catchUp);
        }

        if (!forRecordGift)
        {
            foreach (var unit in units)
            {
                if (unit.Any(c => lockedCycleIds.Contains(c.Id)))
                {
                    continue;
                }

                foreach (var cycle in unit.OrderBy(c => c.ReceptionOrderPosition))
                {
                    AddCycleEntry(cycle, ReceptionEntryType.Cycle.ToApiValue(), CapFor(cycle) - cycle.CycleReceived);
                }
            }
        }

        var result = entries.AsEnumerable();
        if (excludeSelfAsRecipient)
        {
            result = result.Where(e => e.UserId != giverUserId);
        }

        if (maxEntries is int limit)
        {
            return result.Take(limit).ToList();
        }

        return result.ToList();
    }

    private static List<ReceptionOrderEntryDto> TakePrioritizedEntries(
        IReadOnlyList<ReceptionOrderEntryDto> entries,
        int giverUserId,
        bool excludeSelfAsRecipient,
        int limit)
    {
        IEnumerable<ReceptionOrderEntryDto> result = entries;
        if (excludeSelfAsRecipient)
        {
            result = result.Where(e => e.UserId != giverUserId);
        }

        return result.Take(limit).ToList();
    }

    private static List<CrewMemberPlatforms> BuildMiddlemanPool(
        IReadOnlyList<CrewMemberPlatforms> targetCrewMembers,
        IReadOnlyList<CrewMemberPlatforms>? additionalMembersForMiddlemen)
    {
        var pool = new List<CrewMemberPlatforms>(targetCrewMembers);
        if (additionalMembersForMiddlemen is null || additionalMembersForMiddlemen.Count == 0)
        {
            return pool;
        }

        var seen = pool.Select(m => m.UserId).ToHashSet();
        foreach (var member in additionalMembersForMiddlemen)
        {
            if (seen.Add(member.UserId))
            {
                pool.Add(member);
            }
        }

        return pool;
    }

    private async Task<IReadOnlyList<int>> ResolveGiverPlatformIdsAsync(
        int giverUserId,
        IReadOnlyList<CrewMemberPlatforms> targetCrewMembers,
        IReadOnlyList<CrewMemberPlatforms> middlemanPool,
        CancellationToken cancellationToken)
    {
        var fromTarget = targetCrewMembers.FirstOrDefault(m => m.UserId == giverUserId);
        if (fromTarget is not null)
        {
            return fromTarget.PlatformIds;
        }

        var fromPool = middlemanPool.FirstOrDefault(m => m.UserId == giverUserId);
        if (fromPool is not null)
        {
            return fromPool.PlatformIds;
        }

        var giverMember = await ResolveGiverMemberPlatformsAsync(giverUserId, cancellationToken);
        return giverMember?.PlatformIds ?? Array.Empty<int>();
    }

    private async Task<CrewMemberPlatforms?> ResolveGiverMemberPlatformsAsync(
        int giverUserId,
        CancellationToken cancellationToken)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(giverUserId, cancellationToken);
        if (membership is null)
        {
            return null;
        }

        var giverCrewMembers = await mutualAidRepository.GetActiveMembersWithUsersAsync(
            membership.CrewId,
            cancellationToken);
        var giverMembership = giverCrewMembers.FirstOrDefault(m => m.UserId == giverUserId);
        return giverMembership is null
            ? null
            : CrewPaymentPlatformService.MapCrewMemberPlatforms(giverMembership);
    }

    public async Task<NextAidDto?> GetNextAidAsync(int userId, CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return null;
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted)
        {
            return null;
        }

        var entries = await GetReceptionOrderAsync(
            userId,
            1,
            requireGiverInSeason: false,
            excludeSelfAsRecipient: false,
            forRecordGift: false,
            cancellationToken);
        var first = entries.FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        var platformDisplay = ResolveNextAidPlatformDisplay(first, userId);

        return new NextAidDto
        {
            RecipientName = first.Username,
            Amount = first.AmountNeeded,
            IsCurrentUserRecipient = first.UserId == userId,
            IsSameCrew = true,
            RecipientUserId = first.UserId,
            RecipientCrewId = membership.CrewId,
            PlatformDisplayKind = platformDisplay.Kind,
            PlatformName = platformDisplay.Name,
            PlatformHandle = platformDisplay.Handle,
            HasUnverifiedPending = first.HasUnverifiedPending,
            IsUnlimitedNeed = first.IsUnlimitedNeed
        };
    }

    private static (string Kind, string? Name, string? Handle) ResolveNextAidPlatformDisplay(
        ReceptionOrderEntryDto entry,
        int viewerUserId)
    {
        if (entry.UserId == viewerUserId)
        {
            return (NextAidPlatformDisplayKind.None, null, null);
        }

        if (entry.CommonPlatformIds.Count > 0)
        {
            if (!string.IsNullOrEmpty(entry.RecipientPreferredPlatformName))
            {
                var preferred = entry.RecipientPlatformAccounts
                    .FirstOrDefault(a => a.Name == entry.RecipientPreferredPlatformName);
                if (preferred is not null)
                {
                    return (NextAidPlatformDisplayKind.Preferred, preferred.Name, preferred.Handle);
                }
            }

            var common = entry.RecipientPlatformAccounts.FirstOrDefault();
            if (common is not null)
            {
                return (NextAidPlatformDisplayKind.Common, common.Name, common.Handle);
            }
        }

        if (entry.MiddlemanOptions.Count > 0)
        {
            return (NextAidPlatformDisplayKind.MiddlemanNeeded, null, null);
        }

        return (NextAidPlatformDisplayKind.Unavailable, null, null);
    }

    public async Task<SeasonReadyResultDto> MarkSeasonReadyAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new SeasonReadyResultDto { Success = false, Message = "You are not in a crew." };
        }

        if (membership.EstimatedMonthlyContribution is null)
        {
            return new SeasonReadyResultDto { Success = false, Message = "Save your season setup before marking ready." };
        }

        var members = await mutualAidRepository.GetActiveMembersWithUsersAsync(membership.CrewId, cancellationToken);
        var current = members.FirstOrDefault(m => m.UserId == userId);
        if (current is null)
        {
            return new SeasonReadyResultDto { Success = false, Message = "You are not an active member of this crew." };
        }

        if (current.User.PaymentPlatforms.Count == 0)
        {
            await paymentPlatformPortability.EnsureDefaultInPersonPlatformIfNeededAsync(
                userId,
                membership.CrewId,
                cancellationToken);
            current = (await mutualAidRepository.GetActiveMembersWithUsersAsync(membership.CrewId, cancellationToken))
                .FirstOrDefault(m => m.UserId == userId);
            if (current is null || current.User.PaymentPlatforms.Count == 0)
            {
                return new SeasonReadyResultDto { Success = false, Message = "Register at least one payment platform before marking ready." };
            }
        }

        membership.IsSeasonReady = true;

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null)
        {
            return new SeasonReadyResultDto { Success = false, Message = "Crew not found." };
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (crew.SeasonStarted && !membership.IsInSeason)
        {
            await JoinActiveSeasonAsync(crew, membership, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var status = await GetSeasonStatusAsync(userId, cancellationToken);
        return new SeasonReadyResultDto
        {
            Success = true,
            Message = membership.IsInSeason ? "Joined season." : "Marked ready.",
            SeasonStarted = crew.SeasonStarted,
            Status = status
        };
    }

    public async Task<SeasonSetupSaveResultDto> SaveSeasonSetupAsync(
        int userId,
        decimal estimatedMonthlyContribution,
        CancellationToken cancellationToken = default)
    {
        if (estimatedMonthlyContribution < 0)
        {
            return new SeasonSetupSaveResultDto { Success = false, Message = "Estimated monthly contribution cannot be negative." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new SeasonSetupSaveResultDto { Success = false, Message = "You are not in a crew." };
        }

        membership.EstimatedMonthlyContribution = estimatedMonthlyContribution;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var status = await GetSeasonStatusAsync(userId, cancellationToken);
        return new SeasonSetupSaveResultDto
        {
            Success = true,
            Message = "Season setup saved.",
            Status = status
        };
    }

    public async Task<SeasonSetupSaveResultDto> ClearSeasonReadyAsync(int userId, CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new SeasonSetupSaveResultDto { Success = false, Message = "You are not in a crew." };
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null)
        {
            return new SeasonSetupSaveResultDto { Success = false, Message = "Crew not found." };
        }

        if (crew.SeasonStarted)
        {
            return new SeasonSetupSaveResultDto { Success = false, Message = "Cannot change ready status after the season has started." };
        }

        membership.IsSeasonReady = false;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var status = await GetSeasonStatusAsync(userId, cancellationToken);
        return new SeasonSetupSaveResultDto
        {
            Success = true,
            Message = "Ready status cleared.",
            Status = status
        };
    }

    public async Task ApplyGiftReceptionAsync(Gift gift, CancellationToken cancellationToken = default)
    {
        if (gift.ReceptionApplied)
        {
            return;
        }

        await ApplyGiftReceptionForUserAsync(gift, gift.RecipientUserId, cancellationToken);
        gift.ReceptionApplied = true;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ApplyGiftReceptionForUserAsync(
        Gift gift,
        int recipientUserId,
        CancellationToken cancellationToken = default)
    {
        if (!gift.CountsTowardReception)
        {
            return;
        }

        var crew = await mutualAidRepository.GetCrewAsync(gift.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        if (gift.IsRepresentativeGift)
        {
            var representativeMembership = await membershipRepository.GetMembershipAsync(
                recipientUserId,
                gift.CrewId,
                cancellationToken);
            if (representativeMembership is not null)
            {
                representativeMembership.RepresentativeReceivedAmount += gift.Amount;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        // Direct emergency-request gifts: reconcile on confirm (fill emergency cycles / uncovered cash).
        // Do not fall through to primary-cycle reception — that would credit the wrong row.
        if (gift.EmergencyRequestId.HasValue
            && gift.CustomGiftCategory == CustomGiftCategory.Emergency)
        {
            var emergencyRequest = await emergencyRequestRepository.GetByIdWithDetailsAsync(
                gift.EmergencyRequestId.Value,
                cancellationToken);
            if (emergencyRequest is not null)
            {
                var reconciliation = await emergencyReconciliationService.ApplyDirectGiftAsync(
                    emergencyRequest,
                    gift.Amount,
                    cancellationToken);
                if (reconciliation.PrimarySeasonCycleId.HasValue)
                {
                    gift.SeasonCycleId ??= reconciliation.PrimarySeasonCycleId;
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        // Emergency gifts are logged as custom but must credit the emergency segment, not the waterfall.
        // Categorized custom gifts (cycle / survival / other) apply only to the selected category.
        if (gift.IsCustomGift && !gift.EmergencyRequestId.HasValue)
        {
            if (gift.CustomGiftCategory == CustomGiftCategory.Other || !gift.CountsTowardReception)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return;
            }

            if (gift.CustomGiftCategory == CustomGiftCategory.SurvivalThreshold
                || gift.IsSurvivalThreshold)
            {
                await ApplyCustomSurvivalOnlyAsync(gift, recipientUserId, crew, cancellationToken);
            }
            else if (gift.CustomGiftCategory == CustomGiftCategory.Cycle)
            {
                await ApplyCustomCycleOnlyAsync(gift, recipientUserId, crew, cancellationToken);
            }
            else
            {
                // Legacy custom gifts without a category keep the survival → cycle waterfall.
                await ApplyCustomGiftWaterfallAsync(gift, recipientUserId, crew, cancellationToken);
            }

            await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
            await TryEndSeasonAsync(crew, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        var explicitSeasonCycleId = gift.SeasonCycleId;
        var cycle = explicitSeasonCycleId.HasValue
            ? await mutualAidRepository.GetSeasonCycleByIdAsync(explicitSeasonCycleId.Value, cancellationToken)
            : null;

        // Never silently retarget a scoped gift. Falling back to the primary would credit the
        // wrong row and leave emergency/payback segments stuck in reception order.
        if (explicitSeasonCycleId.HasValue && cycle is null)
        {
            throw new InvalidOperationException(
                $"Gift {gift.Id} targets SeasonCycleId {explicitSeasonCycleId.Value}, which was not found.");
        }

        if (cycle is not null && cycle.UserId != recipientUserId)
        {
            throw new InvalidOperationException(
                $"Gift {gift.Id} recipient {recipientUserId} does not own SeasonCycleId {cycle.Id} (owner {cycle.UserId}).");
        }

        if (cycle is null && gift.EmergencyRequestId.HasValue)
        {
            var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
                gift.CrewId,
                crew.CurrentSeasonStartDate.Value,
                cancellationToken);
            cycle = cycles
                .Where(c => c.EmergencyRequestId == gift.EmergencyRequestId && !c.CycleCompleted)
                .OrderBy(c => c.ReceptionOrderPosition)
                .FirstOrDefault();
        }

        if (cycle is null)
        {
            // Unscoped gifts: first incomplete row for the recipient, including payback/emergency
            // segments (not primary-only). Primary-only fallback skipped paybacks and left them
            // visible after a full-amount confirm.
            cycle = await FindIncompleteCycleForUserAsync(
                gift.CrewId,
                recipientUserId,
                crew.CurrentSeasonStartDate.Value,
                cancellationToken);
        }

        // Survival-threshold gifts burn MonthlySurvivalThreshold.ReceivedAmount even when the
        // recipient has no incomplete season cycle (cycle completed / survival-only). Previously
        // a null cycle returned early, left ReceptionApplied=true, and amount remaining stuck.
        var isSurvivalGift = gift.IsSurvivalThreshold && AreSurvivalThresholdsEnabled(crew);
        if (isSurvivalGift)
        {
            await ApplyToThresholdForUserAsync(gift, recipientUserId, cancellationToken);
        }

        if (cycle is null)
        {
            if (isSurvivalGift)
            {
                // Credit a primary cycle's survival totals when one exists (even if completed).
                var primary = await mutualAidRepository.GetPrimarySeasonCycleAsync(
                    gift.CrewId,
                    recipientUserId,
                    crew.CurrentSeasonStartDate.Value,
                    cancellationToken);
                if (primary is not null)
                {
                    primary.TotalReceptionAmount += gift.Amount;
                    primary.SurvivalThresholdReceived += gift.Amount;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        cycle.TotalReceptionAmount += gift.Amount;

        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var membership = await membershipRepository.GetMembershipAsync(recipientUserId, gift.CrewId, cancellationToken);
        var isFinancialMember = membership is not null
            && await IsFinancialMemberAsync(recipientUserId, gift.CrewId, membership, cancellationToken);
        var effectiveMemberCap = GetEffectiveCycleCap(true, crew, capacityContext);
        var effectiveNonMemberCap = GetEffectiveCycleCap(false, crew, capacityContext);
        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            cycle,
            isFinancialMember,
            effectiveMemberCap,
            effectiveNonMemberCap);

        var cycleReceivedBefore = cycle.CycleReceived;

        if (isSurvivalGift)
        {
            cycle.SurvivalThresholdReceived += gift.Amount;
            // Threshold burn already applied above.
        }
        else if (cycle.CycleCompleted)
        {
            // Catch-up: grow CycleReceived while keeping CycleCompleted true.
            var room = Math.Max(0m, effectiveCap - cycle.CycleReceived);
            if (room > 0)
            {
                cycle.CycleReceived += Math.Min(gift.Amount, room);
                if (cycle.CycleReceived >= effectiveCap)
                {
                    cycle.CycleCapAtCompletion = effectiveCap;
                }
            }
        }
        else
        {
            // Do not set HasCycleStarted here; RefreshHasCycleStartedForCrewAsync owns that.
            var cycleRoom = effectiveCap - cycle.CycleReceived;
            if (cycleRoom > 0)
            {
                cycle.CycleReceived += Math.Min(gift.Amount, cycleRoom);
            }

            var newlyCompleted = TryMarkCycleCompleted(cycle, effectiveCap);
            if (newlyCompleted)
            {
                await AnnounceCycleCompletedAsync(crew, cycle, cancellationToken);
            }
        }

        await CreditEmergencyRequestForSegmentReceptionAsync(
            gift,
            cycle,
            cycle.CycleReceived - cycleReceivedBefore,
            cancellationToken);

        await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
        await TryEndSeasonAsync(crew, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task OnCrewmatePriorityChangedAsync(int userId, CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null || !membership.IsInSeason)
        {
            return;
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var newScore = await GetPriorityScoreForUserAsync(
            userId,
            crew.Id,
            cancellationToken,
            excludeActiveSeasonContributions: false);
        membership.CurrentPriorityScore = newScore;

        await RepositionCrewmateInReceptionOrderAsync(crew, userId, newScore, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task OnInNeedOfAidChangedAsync(
        int userId,
        bool isInNeedOfAid,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null || !membership.IsInSeason)
        {
            return;
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        if (isInNeedOfAid)
        {
            await ReenterOrCreateCurrentSeasonPrimaryAsync(crew, membership, cancellationToken);
        }
        else
        {
            await CompleteCurrentSeasonCyclesForUserAsync(crew, userId, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureCurrentMonthSurvivalThresholdsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return;
        }

        var crew = await mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted)
        {
            return;
        }

        await TryCreateCurrentMonthThresholdsAsync(crew, cancellationToken);
    }

    public async Task CreditLifetimeContributionForGiftAsync(Gift gift, CancellationToken cancellationToken = default)
    {
        if (!GiftLifetimeContribution.CountsTowardLifetimeTotal(gift))
        {
            return;
        }

        var membership = await membershipRepository.GetMembershipAsync(
            gift.GiverUserId,
            gift.CrewId,
            cancellationToken);
        if (membership?.LifetimeContributionOverride is not decimal current)
        {
            // No override: gift-derived lifetime totals pick this gift up automatically.
            return;
        }

        // Override replaces gift sums — bump it so confirmed gifts still increase lifetime.
        membership.LifetimeContributionOverride = current + gift.Amount;
    }

    public async Task OnCrewContributionsChangedAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        await EnsureNextSeasonCyclesAsync(crewId, cancellationToken);
        crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken) ?? crew;
        if (!crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        await TryCreateCurrentMonthThresholdsAsync(crew, cancellationToken);

        var currentSeasonStart = crew.CurrentSeasonStartDate.Value;

        var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crewId, cancellationToken);
        if (participants.Count > 0)
        {
            var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
            var crewLifetime = await mutualAidRepository.GetCrewLifetimeContributionsAsync(
                crewId,
                before: null,
                cancellationToken);
            var lifetimes = await mutualAidRepository.GetLifetimeContributionsForUsersAsync(
                crewId,
                participants.Select(p => p.UserId).ToList(),
                before: null,
                cancellationToken);
            var memberStatus = await BuildFinancialMemberStatusAsync(crew, participants, cancellationToken);
            var isFirstSeason = await IsCrewFirstGivingSeasonAsync(
                crewId,
                currentSeasonStart,
                cancellationToken);

            Dictionary<int, decimal>? firstSeasonUserSeeds = null;
            if (isFirstSeason)
            {
                var seedMembers = await mutualAidRepository.GetSeasonContributionMembersAsync(
                    crewId,
                    cancellationToken);
                var seedLifetimes = await mutualAidRepository.GetLifetimeContributionsForUsersAsync(
                    crewId,
                    seedMembers.Select(m => m.UserId).ToList(),
                    before: null,
                    cancellationToken);
                crewLifetime = 0m;
                firstSeasonUserSeeds = new Dictionary<int, decimal>();
                foreach (var member in seedMembers)
                {
                    var lifetime = seedLifetimes.GetValueOrDefault(member.UserId);
                    var estimate = member.EstimatedMonthlyContribution ?? 0m;
                    var seeded = Math.Max(lifetime, estimate);
                    crewLifetime += seeded;
                    firstSeasonUserSeeds[member.UserId] = seeded;
                }
            }

            foreach (var participant in participants)
            {
                if (participant.User is null)
                {
                    continue;
                }

                var userLifetime = firstSeasonUserSeeds is not null
                    && firstSeasonUserSeeds.TryGetValue(participant.UserId, out var seededUser)
                    ? seededUser
                    : lifetimes.GetValueOrDefault(participant.UserId);

                participant.CurrentPriorityScore = MutualAidCalculationService.CalculatePriorityScore(
                    participant.User,
                    participant,
                    memberStatus.GetValueOrDefault(participant.UserId),
                    crewLifetime,
                    userLifetime,
                    capacityContext.SurvivalThresholdAmount);
            }
        }

        await ReorderUnlockedUnitsForSeasonAsync(
            crew,
            currentSeasonStart,
            lockLeaderSlots: true,
            cancellationToken);

        if (crew.NextSeasonStartDate.HasValue)
        {
            await ReorderUnlockedUnitsForSeasonAsync(
                crew,
                crew.NextSeasonStartDate.Value,
                lockLeaderSlots: false,
                cancellationToken);
        }

        if (crew.FollowingSeasonStartDate.HasValue)
        {
            await ReorderUnlockedUnitsForSeasonAsync(
                crew,
                crew.FollowingSeasonStartDate.Value,
                lockLeaderSlots: false,
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task TryEndSeasonIfCompleteAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted)
        {
            return;
        }

        await TryEndSeasonAsync(crew, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task ReorderUnlockedUnitsForSeasonAsync(
        Crew crew,
        DateTime seasonStartDate,
        bool lockLeaderSlots,
        CancellationToken cancellationToken)
    {
        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            seasonStartDate,
            cancellationToken)).ToList();
        if (cycles.Count == 0)
        {
            return;
        }

        var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
        foreach (var primary in cycles.Where(c => !c.CycleCompleted && IsPrimaryCycle(c)))
        {
            var score = participants.FirstOrDefault(p => p.UserId == primary.UserId)?.CurrentPriorityScore
                ?? primary.PriorityScoreAtSeasonStart;
            primary.PriorityScoreAtSeasonStart = score;
        }

        var incomplete = cycles
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();
        var units = BuildIncompleteUnits(incomplete, cycles);
        if (units.Count <= 1)
        {
            return;
        }

        var locked = new List<List<SeasonCycle>>();
        var lockedCycleIds = new HashSet<int>();
        if (lockLeaderSlots)
        {
            var (leader, runnerUp) = FindLockedLeaderAndRunnerUp(cycles);

            void AddLocked(SeasonCycle? anchor)
            {
                if (anchor is null)
                {
                    return;
                }

                var unit = units.FirstOrDefault(u => u.Any(c => c.Id == anchor.Id));
                if (unit is null || unit.Any(c => lockedCycleIds.Contains(c.Id)))
                {
                    return;
                }

                locked.Add(unit);
                foreach (var cycle in unit)
                {
                    lockedCycleIds.Add(cycle.Id);
                }
            }

            AddLocked(leader);
            AddLocked(runnerUp);
        }

        var unlocked = units
            .Where(u => !u.Any(c => lockedCycleIds.Contains(c.Id)))
            .OrderByDescending(u =>
            {
                var primary = u.LastOrDefault(IsPrimaryCycle);
                return primary?.PriorityScoreAtSeasonStart ?? u[0].PriorityScoreAtSeasonStart;
            })
            .ThenBy(u => u.Min(c => c.ReceptionOrderPosition))
            .ToList();

        var orderedUnits = locked.Concat(unlocked).ToList();
        var position = incomplete.Min(c => c.ReceptionOrderPosition);
        foreach (var unit in orderedUnits)
        {
            foreach (var cycle in unit.OrderBy(c => c.ReceptionOrderPosition))
            {
                cycle.ReceptionOrderPosition = position++;
            }
        }
    }

    public async Task EnsureNextSeasonCyclesAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crewId, cancellationToken);
        if (participants.Count == 0)
        {
            return;
        }

        EnsureFutureSeasonPlaceholders(crew);

        // Backfill provisional flags on future primaries created before CapIsProvisional existed.
        await BackfillProvisionalFutureCyclesAsync(crew, cancellationToken);

        foreach (var seasonStart in GetFutureSeasonStarts(crew))
        {
            await EnsureSeasonCyclesForParticipantsAsync(
                crew,
                participants,
                seasonStart,
                lockLeaderSlots: false,
                provisional: true,
                cancellationToken);
        }

        // The incomplete-primary floor reads the database. Unsaved future rows are invisible
        // to it, so a joiner who only has this season's primary looks short and the loop
        // below would insert the same extra season twice (unique index on the primary).
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var ensuredDates = new HashSet<DateTime>(GetFutureSeasonStarts(crew));

        // Keep adding future seasons until every participant has ≥2 incomplete primaries.
        const int minIncomplete = 2;
        for (var guard = 0; guard < 5; guard++)
        {
            if (!await AnyParticipantBelowIncompletePrimaryFloorAsync(crew, participants, minIncomplete, cancellationToken))
            {
                break;
            }

            var knownDates = (await mutualAidRepository.GetSeasonStartDatesOnOrAfterAsync(
                crew.Id,
                crew.CurrentSeasonStartDate.Value,
                cancellationToken)).ToList();
            knownDates.AddRange(ensuredDates);
            knownDates.AddRange(GetFutureSeasonStarts(crew));
            var extraStart = knownDates.DefaultIfEmpty(crew.CurrentSeasonStartDate.Value).Max().AddTicks(1);
            while (!ensuredDates.Add(extraStart))
            {
                extraStart = extraStart.AddTicks(1);
            }

            await EnsureSeasonCyclesForParticipantsAsync(
                crew,
                participants,
                extraStart,
                lockLeaderSlots: false,
                provisional: true,
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private static void EnsureFutureSeasonPlaceholders(Crew crew)
    {
        var current = crew.CurrentSeasonStartDate!.Value;
        if (!crew.NextSeasonStartDate.HasValue || crew.NextSeasonStartDate.Value <= current)
        {
            crew.NextSeasonStartDate = current.AddTicks(1);
        }

        if (!crew.FollowingSeasonStartDate.HasValue
            || crew.FollowingSeasonStartDate.Value <= crew.NextSeasonStartDate.Value)
        {
            crew.FollowingSeasonStartDate = crew.NextSeasonStartDate.Value.AddTicks(1);
        }
    }

    private async Task BackfillProvisionalFutureCyclesAsync(Crew crew, CancellationToken cancellationToken)
    {
        var current = crew.CurrentSeasonStartDate!.Value;
        var seasonDates = await mutualAidRepository.GetSeasonStartDatesOnOrAfterAsync(
            crew.Id,
            current.AddTicks(1),
            cancellationToken);

        foreach (var seasonStart in seasonDates)
        {
            if (seasonStart <= current)
            {
                continue;
            }

            var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crew.Id, seasonStart, cancellationToken);
            foreach (var cycle in cycles.Where(c =>
                IsPrimaryCycle(c)
                && !c.CycleCompleted
                && !c.UsesSegmentCap
                && !c.CapIsProvisional))
            {
                // Unlock amounts until this future season starts; keep any prior split reservations at 0.
                cycle.CapIsProvisional = true;
                cycle.CycleCapAtStart = 0m;
                cycle.SplitReservedAmount = Math.Max(0m, cycle.SplitReservedAmount);
            }
        }
    }

    private static IReadOnlyList<DateTime> GetFutureSeasonStarts(Crew crew)
    {
        var dates = new List<DateTime>();
        if (crew.NextSeasonStartDate.HasValue)
        {
            dates.Add(crew.NextSeasonStartDate.Value);
        }

        if (crew.FollowingSeasonStartDate.HasValue)
        {
            dates.Add(crew.FollowingSeasonStartDate.Value);
        }

        return dates.Distinct().OrderBy(d => d).ToList();
    }

    private async Task<bool> AnyParticipantBelowIncompletePrimaryFloorAsync(
        Crew crew,
        IReadOnlyList<CrewMembership> participants,
        int minIncomplete,
        CancellationToken cancellationToken)
    {
        var seasonDates = (await mutualAidRepository.GetSeasonStartDatesOnOrAfterAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken)).ToList();
        foreach (var future in GetFutureSeasonStarts(crew))
        {
            if (!seasonDates.Contains(future))
            {
                seasonDates.Add(future);
            }
        }

        var incompleteByUser = new Dictionary<int, int>();
        foreach (var seasonStart in seasonDates.Distinct())
        {
            var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crew.Id, seasonStart, cancellationToken);
            foreach (var primary in cycles.Where(c => IsPrimaryCycle(c) && !c.CycleCompleted))
            {
                incompleteByUser[primary.UserId] = incompleteByUser.GetValueOrDefault(primary.UserId) + 1;
            }
        }

        return participants.Any(p => incompleteByUser.GetValueOrDefault(p.UserId) < minIncomplete);
    }

    public async Task RecalculateCapsAfterMembershipChangeAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        // Do not overwrite SeasonMemberCycleCap / SeasonNonMemberCycleCap — those stay frozen.
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crew.Id, crew.CurrentSeasonStartDate.Value, cancellationToken);

        foreach (var cycle in cycles)
        {
            decimal cap;
            if (cycle.UsesSegmentCap || !IsPrimaryCycle(cycle))
            {
                cap = cycle.CycleCapAtStart;
            }
            else
            {
                cap = await GetEffectiveCycleCapForUserAsync(
                    cycle.UserId,
                    crew,
                    capacityContext,
                    cancellationToken);
            }

            UpdateCycleCompletion(cycle, cap);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveMemberFromSeasonAsync(int crewId, int userId, CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetMembershipAsync(userId, crewId, cancellationToken);
        if (membership is null)
        {
            return;
        }

        membership.IsInSeason = false;
        membership.IsSeasonReady = false;
        membership.GivingSeasonJoinedAt = null;

        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew?.SeasonStarted == true && crew.CurrentSeasonStartDate.HasValue)
        {
            var seasonDates = new List<DateTime> { crew.CurrentSeasonStartDate.Value };
            if (crew.NextSeasonStartDate.HasValue)
            {
                seasonDates.Add(crew.NextSeasonStartDate.Value);
            }

            if (crew.FollowingSeasonStartDate.HasValue)
            {
                seasonDates.Add(crew.FollowingSeasonStartDate.Value);
            }

            foreach (var seasonStart in seasonDates.Distinct())
            {
                var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
                    crewId,
                    seasonStart,
                    cancellationToken);
                foreach (var cycle in cycles.Where(c => c.UserId == userId))
                {
                    if (!cycle.CycleCompleted)
                    {
                        cycle.CycleCompleted = true;
                        cycle.CycleCompletedAt ??= DateTime.UtcNow;
                    }

                    // Left members must not keep catch-up slots in reception order.
                    cycle.CatchUpVisible = false;
                }
            }

            await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
            // Completing a leaver's incompletes must not leave the season stuck waiting on them.
            await TryEndSeasonAsync(crew, cancellationToken);
        }

        // Drop open survival thresholds so the leaver no longer appears in reception order.
        var openThresholds = (await mutualAidRepository.GetUnsatisfiedThresholdsAsync(crewId, cancellationToken))
            .Where(t => t.UserId == userId)
            .ToList();
        foreach (var threshold in openThresholds)
        {
            threshold.Satisfied = true;
        }

        // Cancel open emergency requests so fleet/crew emergency lists stay current.
        // Do not touch other members' payback cycles — those stay open so offerers keep
        // their full reception package when the requester leaves.
        var openEmergencies = (await emergencyRequestRepository.GetOpenByCrewIdAsync(crewId, cancellationToken))
            .Where(r => r.RequesterUserId == userId)
            .ToList();
        foreach (var emergency in openEmergencies)
        {
            emergency.Status = EmergencyRequestStatus.Cancelled;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordEmergencySacrificeAsync(
        int crewId,
        int sacrificerUserId,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetMembershipAsync(sacrificerUserId, crewId, cancellationToken);
        if (membership is null)
        {
            return;
        }

        membership.EmergencySacrificesThisSeason++;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordIntermediaryFailureAsync(
        int crewId,
        int intermediaryUserId,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetMembershipAsync(intermediaryUserId, crewId, cancellationToken);
        if (membership is null)
        {
            return;
        }

        membership.IntermediaryFailedCompletions++;

        var now = DateTime.UtcNow;
        var monthKey = now.Year * 100 + now.Month;
        if (membership.IntermediaryFailureMonthKey != monthKey)
        {
            membership.IntermediaryFailureMonthKey = monthKey;
            membership.IntermediaryFailuresInMonth = 1;
        }
        else
        {
            membership.IntermediaryFailuresInMonth++;
        }

        // Lose the role after two consecutive failures, or two failures in the same calendar month.
        if (membership.IntermediaryFailedCompletions >= 2
            || membership.IntermediaryFailuresInMonth >= 2)
        {
            membership.IsIntermediary = false;
            membership.IntermediaryFailedCompletions = 0;
            membership.IntermediaryFailuresInMonth = 0;
            membership.IntermediaryFailureMonthKey = 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordIntermediarySuccessAsync(
        int crewId,
        int intermediaryUserId,
        CancellationToken cancellationToken = default)
    {
        var membership = await membershipRepository.GetMembershipAsync(intermediaryUserId, crewId, cancellationToken);
        if (membership is null)
        {
            return;
        }

        // A successful completion breaks the consecutive-failure streak only.
        membership.IntermediaryFailedCompletions = 0;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<decimal> GetPriorityScoreForUserAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool assumeInNeedNonOrganizerForLot = false,
        DateTime? seasonStartAnchor = null)
    {
        var breakdown = await GetPriorityScoreBreakdownForUserAsync(
            userId,
            crewId,
            cancellationToken,
            excludeActiveSeasonContributions,
            assumeInNeedNonOrganizerForLot,
            seasonStartAnchor);
        return breakdown.Score;
    }

    public async Task<PriorityScoreBreakdown> GetPriorityScoreBreakdownForUserAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool assumeInNeedNonOrganizerForLot = false,
        DateTime? seasonStartAnchor = null)
    {
        var inputs = await LoadPriorityInputsAsync(
            userId,
            crewId,
            excludeActiveSeasonContributions,
            seasonStartAnchor,
            cancellationToken);
        if (inputs is null)
        {
            return EmptyPriorityBreakdown();
        }

        return MutualAidCalculationService.CalculatePriorityScoreBreakdown(
            inputs.Membership.User,
            inputs.Membership,
            await IsFinancialMemberAsync(
                userId,
                crewId,
                inputs.Membership,
                cancellationToken,
                excludeActiveSeasonContributions,
                ignoreOrganizerRole: assumeInNeedNonOrganizerForLot),
            inputs.CrewLifetime,
            inputs.UserLifetime,
            inputs.SurvivalThresholdAmount,
            demoteOrganizerToLastPlace: !assumeInNeedNonOrganizerForLot);
    }

    /// <summary>
    /// True when the crew has never had a giving season that started before <paramref name="seasonAnchor"/>.
    /// </summary>
    private async Task<bool> IsCrewFirstGivingSeasonAsync(
        int crewId,
        DateTime seasonAnchor,
        CancellationToken cancellationToken)
    {
        var previous = await mutualAidRepository.GetPreviousSeasonStartDateAsync(
            crewId,
            seasonAnchor,
            cancellationToken);
        return previous is null;
    }

    /// <summary>
    /// On a crew's first season, seed priority inputs with estimated monthly contribution
    /// (personal max + crew sum of per-member maxes) so emergency and relative giving matter
    /// before lifetime gifts exist.
    /// </summary>
    private async Task<(decimal CrewLifetime, decimal UserLifetime)> ApplyFirstSeasonEstimateSeedsAsync(
        int crewId,
        int userId,
        decimal userLifetime,
        decimal? userEstimatedMonthlyContribution,
        DateTime? contributionCutoff,
        CancellationToken cancellationToken)
    {
        var members = await mutualAidRepository.GetSeasonContributionMembersAsync(crewId, cancellationToken);
        if (members.Count == 0)
        {
            var estimate = userEstimatedMonthlyContribution ?? 0m;
            return (Math.Max(userLifetime, estimate), Math.Max(userLifetime, estimate));
        }

        var lifetimes = await mutualAidRepository.GetLifetimeContributionsForUsersAsync(
            crewId,
            members.Select(m => m.UserId).ToList(),
            contributionCutoff,
            cancellationToken);

        var seededCrew = 0m;
        foreach (var member in members)
        {
            var lifetime = lifetimes.GetValueOrDefault(member.UserId);
            var estimate = member.EstimatedMonthlyContribution ?? 0m;
            seededCrew += Math.Max(lifetime, estimate);
        }

        var userEstimate = userEstimatedMonthlyContribution
            ?? members.FirstOrDefault(m => m.UserId == userId)?.EstimatedMonthlyContribution
            ?? 0m;
        var seededUser = Math.Max(userLifetime, userEstimate);
        return (seededCrew, seededUser);
    }

    
    private async Task<decimal> GetHonoraryPeerAverageContributionsAsync(
        int crewId,
        int honoraryUserId,
        DateTime? contributionCutoff,
        CancellationToken cancellationToken)
    {
        var peers = await mutualAidRepository.GetActiveMembersWithUsersAsync(crewId, cancellationToken);
        var peerIds = peers
            .Where(peer => peer.UserId != honoraryUserId && !peer.IsBanned)
            .Select(peer => peer.UserId)
            .Distinct()
            .ToList();
        var lifetimes = await mutualAidRepository.GetLifetimeContributionsForUsersAsync(
            crewId,
            peerIds,
            contributionCutoff,
            cancellationToken);
        var totals = peerIds.Select(id => lifetimes.GetValueOrDefault(id)).ToList();

        if (totals.Count == 0)
        {
            return 0m;
        }

        return totals.Average();
    }

public async Task<bool> IsFinancialMemberAsync(
        int userId,
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool ignoreOrganizerRole = false)
    {
        if (ignoreOrganizerRole)
        {
            if (CrewRoleMapper.HasAnyRoleExceptOrganizer(membership))
            {
                return true;
            }
        }
        else if (CrewRoleMapper.HasAnyRole(membership))
        {
            return true;
        }

        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        DateTime? createdBefore = null;
        if (excludeActiveSeasonContributions)
        {
            createdBefore = crew?.CurrentSeasonStartDate;
        }

        var average = await GetCrewmateMonthlyContributionAverageAsync(
            membership,
            DateTime.UtcNow,
            includeLibraryOfThings: true,
            createdBefore,
            cancellationToken);

        var floor = crew?.FinancialMembershipContributionFloor ?? 0m;
        return floor <= 0m ? average > 0m : average >= floor;
    }

    public IReadOnlyList<int> FindMiddlemen(int giverUserId, int recipientUserId, IReadOnlyList<CrewMemberPlatforms> members)
    {
        var giver = members.FirstOrDefault(m => m.UserId == giverUserId);
        var recipient = members.FirstOrDefault(m => m.UserId == recipientUserId);
        if (giver is null || recipient is null)
        {
            return Array.Empty<int>();
        }

        if (giver.PlatformIds.Intersect(recipient.PlatformIds).Any())
        {
            return Array.Empty<int>();
        }

        return members
            .Where(m => m.IsIntermediary
                && m.UserId != giverUserId
                && m.UserId != recipientUserId
                && m.PlatformIds.Intersect(giver.PlatformIds).Any()
                && m.PlatformIds.Intersect(recipient.PlatformIds).Any())
            .Select(m => m.UserId)
            .ToList();
    }

    private ReceptionOrderEntryDto BuildEntry(
        int recipientUserId,
        string username,
        decimal need,
        string entryType,
        int? thresholdId,
        int? cycleUserId,
        int? seasonCycleId,
        int giverUserId,
        IReadOnlyList<int> giverPlatformIds,
        IReadOnlyList<CrewMemberPlatforms> members,
        decimal pendingUnverifiedAmount = 0m,
        bool hasUnverifiedPending = false,
        bool isUnlimitedNeed = false,
        bool isEmergencyCycle = false,
        bool isPaybackCycle = false,
        int? year = null,
        int? month = null)
    {
        var recipientMember = members.FirstOrDefault(m => m.UserId == recipientUserId);
        var recipientPlatforms = recipientMember?.PlatformIds ?? Array.Empty<int>();
        var middlemanIds = FindMiddlemen(giverUserId, recipientUserId, members);
        var middlemanOptions = members
            .Where(m => middlemanIds.Contains(m.UserId))
            .Select(m =>
            {
                var sharedIds = giverPlatformIds.Intersect(m.PlatformIds).ToHashSet();
                return new MiddlemanOptionDto
                {
                    UserId = m.UserId,
                    Username = m.Username,
                    CommonPlatformIds = sharedIds.ToList(),
                    PlatformAccounts = m.PlatformAccounts
                        .Where(p => sharedIds.Contains(p.PlatformId))
                        .ToList()
                };
            })
            .ToList();

        var commonPlatformIds = giverPlatformIds.Intersect(recipientPlatforms).ToList();
        var hasDirectPlatform = commonPlatformIds.Count > 0;

        return new ReceptionOrderEntryDto
        {
            UserId = recipientUserId,
            Username = username,
            AmountNeeded = MutualAidCalculationService.CeilingToWholeDollar(need),
            EntryType = entryType,
            ThresholdId = thresholdId,
            Year = year,
            Month = month,
            CycleUserId = cycleUserId,
            SeasonCycleId = seasonCycleId,
            MiddlemanOptions = middlemanOptions,
            DefaultMiddlemanId = middlemanOptions.Count == 1 ? middlemanOptions[0].UserId : null,
            NoSuitableMiddleman = !hasDirectPlatform && middlemanOptions.Count == 0,
            GiverPlatformIds = giverPlatformIds.ToList(),
            RecipientPlatformIds = recipientPlatforms.ToList(),
            CommonPlatformIds = commonPlatformIds,
            RecipientPreferredPlatformName = recipientMember?.PreferredPlatformName,
            RecipientPreferredPlatformHandle = recipientMember?.PreferredPlatformHandle,
            RecipientPlatformAccounts = recipientMember?.PlatformAccounts
                .Where(p => commonPlatformIds.Contains(p.PlatformId))
                .ToList() ?? [],
            HasUnverifiedPending = hasUnverifiedPending,
            PendingUnverifiedAmount = Math.Round(pendingUnverifiedAmount, 2),
            IsUnlimitedNeed = isUnlimitedNeed,
            IsEmergencyCycle = isEmergencyCycle,
            IsPaybackCycle = isPaybackCycle
        };
    }

    public async Task<bool> StartSeasonFromReadyAndPrimedAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || crew.SeasonStarted)
        {
            return false;
        }

        var readyMembers = await mutualAidRepository.GetSeasonReadyMembersAsync(crew.Id, cancellationToken);
        if (readyMembers.Count < 3)
        {
            return false;
        }

        var autoJoinMembers = await mutualAidRepository.GetAutoJoinSeasonMembersAsync(crew.Id, cancellationToken);
        var participantsByUserId = readyMembers.ToDictionary(m => m.UserId);
        foreach (var member in autoJoinMembers)
        {
            participantsByUserId.TryAdd(member.UserId, member);
        }

        await StartFirstSeasonAsync(crew, participantsByUserId.Values.ToList(), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task StartFirstSeasonAsync(
        Crew crew,
        IReadOnlyList<CrewMembership> readyMembers,
        CancellationToken cancellationToken)
    {
        if (readyMembers.Count < 3)
        {
            return;
        }

        crew.SeasonStarted = true;
        crew.CurrentSeasonStartDate = DateTime.UtcNow;

        foreach (var member in readyMembers)
        {
            member.IsInSeason = true;
            member.GivingSeasonJoinedAt ??= DateTime.UtcNow;
        }

        await InitializeSeasonStateAsync(crew, readyMembers, cancellationToken);

        var seasonGift = await AddCelebratoryGiftLogEntryAndSaveAsync(
            crew,
            GiftType.SeasonStarted,
            actorUserId: crew.CreatedByUserId,
            cancellationToken);

        await notificationService.NotifyCrewAsync(
            crew.Id,
            NotificationKind.NewSeason,
            "New season",
            "A new mutual aid season has started.",
            GiftLogActionUrl(seasonGift.Id),
            relatedEntityId: seasonGift.Id,
            cancellationToken: cancellationToken);
    }

    private async Task JoinActiveSeasonAsync(Crew crew, CrewMembership membership, CancellationToken cancellationToken)
    {
        membership.IsInSeason = true;
        membership.GivingSeasonJoinedAt ??= DateTime.UtcNow;
        membership.CurrentPriorityScore = await GetPriorityScoreForUserAsync(membership.UserId, crew.Id, cancellationToken);

        var inNeedOfAid = await ResolveInNeedOfAidAsync(membership, cancellationToken);
        await EnsureCurrentSeasonPrimaryCycleAsync(
            crew,
            membership,
            cancellationToken,
            markCompleted: !inNeedOfAid,
            appendToEnd: true);

        // Store the in-season flag and this season's primary before future-season work.
        // Those queries filter IsInSeason in SQL and do not see unsaved rows, so a future
        // date that matches this season would otherwise insert a second primary.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await EnsureNextSeasonCyclesAsync(crew.Id, cancellationToken);
    }

    private async Task<bool> ResolveInNeedOfAidAsync(CrewMembership membership, CancellationToken cancellationToken)
    {
        if (membership.User is not null)
        {
            return membership.User.InNeedOfAid;
        }

        var members = await mutualAidRepository.GetActiveMembersWithUsersAsync(membership.CrewId, cancellationToken);
        return members.FirstOrDefault(m => m.UserId == membership.UserId)?.User.InNeedOfAid != false;
    }

    private async Task EnsureCurrentSeasonPrimaryCycleAsync(
        Crew crew,
        CrewMembership membership,
        CancellationToken cancellationToken,
        bool markCompleted = false,
        bool appendToEnd = false)
    {
        if (!crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var existingPrimary = await mutualAidRepository.GetPrimarySeasonCycleAsync(
            crew.Id,
            membership.UserId,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken);
        if (existingPrimary is not null)
        {
            if (markCompleted && !existingPrimary.CycleCompleted)
            {
                existingPrimary.CycleCompleted = true;
                existingPrimary.CycleCompletedAt ??= DateTime.UtcNow;
                existingPrimary.HasCycleStarted = false;
            }
            else if (!markCompleted && existingPrimary.CycleCompleted)
            {
                await ReopenPrimaryIfUnsatisfiedAsync(crew, membership, existingPrimary, cancellationToken);
            }

            return;
        }

        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken)).ToList();
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var isMember = await IsFinancialMemberAsync(membership.UserId, crew.Id, membership, cancellationToken);
        var cycleCap = GetEffectiveCycleCap(isMember, crew, capacityContext);
        int insertPosition;
        if (appendToEnd)
        {
            // A mid-season join must not splice into an accountant's order or split an
            // emergency/payback package by shifting every later row.
            insertPosition = cycles.Count == 0 ? 0 : cycles.Max(c => c.ReceptionOrderPosition) + 1;
        }
        else
        {
            insertPosition = GetInsertPositionForNewCycle(cycles, membership.CurrentPriorityScore);
            foreach (var cycle in cycles.Where(c => c.ReceptionOrderPosition >= insertPosition))
            {
                cycle.ReceptionOrderPosition++;
            }
        }

        var now = DateTime.UtcNow;
        await mutualAidRepository.AddSeasonCycleAsync(new SeasonCycle
        {
            CrewId = crew.Id,
            UserId = membership.UserId,
            SeasonStartDate = crew.CurrentSeasonStartDate.Value,
            CycleCapAtStart = cycleCap,
            TotalReceptionAmount = 0m,
            SurvivalThresholdReceived = 0m,
            CycleReceived = 0m,
            CycleCompleted = markCompleted,
            CycleCompletedAt = markCompleted ? now : null,
            PriorityScoreAtSeasonStart = membership.CurrentPriorityScore,
            ReceptionOrderPosition = insertPosition,
            HasCycleStarted = false
        }, cancellationToken);
    }

    private async Task ReenterOrCreateCurrentSeasonPrimaryAsync(
        Crew crew,
        CrewMembership membership,
        CancellationToken cancellationToken)
    {
        membership.CurrentPriorityScore = await GetPriorityScoreForUserAsync(
            membership.UserId,
            crew.Id,
            cancellationToken);

        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken)).ToList();

        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var isMember = await IsFinancialMemberAsync(
            membership.UserId,
            crew.Id,
            membership,
            cancellationToken);

        // Forgiven emergency/payback segments stay complete on re-opt-in; only reopen the primary.

        var primary = cycles
            .Where(c => c.UserId == membership.UserId && IsPrimaryCycle(c))
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();

        if (primary is null)
        {
            await EnsureCurrentSeasonPrimaryCycleAsync(crew, membership, cancellationToken);
            await EnsureNextSeasonCyclesAsync(crew.Id, cancellationToken);
            await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
            return;
        }

        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            primary,
            isMember,
            GetEffectiveCycleCap(true, crew, capacityContext),
            GetEffectiveCycleCap(false, crew, capacityContext));

        if (primary.CycleReceived >= effectiveCap)
        {
            await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
            return;
        }

        primary.CycleCompleted = false;
        primary.CycleCompletedAt = null;
        primary.PriorityScoreAtSeasonStart = membership.CurrentPriorityScore;
        await EnsureNextSeasonCyclesAsync(crew.Id, cancellationToken);
        await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
    }

    private async Task CompleteCurrentSeasonCyclesForUserAsync(
        Crew crew,
        int userId,
        CancellationToken cancellationToken)
    {
        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken)).ToList();

        var membership = await membershipRepository.GetMembershipAsync(userId, crew.Id, cancellationToken);
        var isMember = membership is not null
            && await IsFinancialMemberAsync(userId, crew.Id, membership, cancellationToken);
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var emergencyCapacity = new EmergencyCapacityContext
        {
            MemberCycleCap = GetEffectiveCycleCap(true, crew, capacityContext),
            NonMemberCycleCap = GetEffectiveCycleCap(false, crew, capacityContext),
            SurvivalThresholdAmount = capacityContext.SurvivalThresholdAmount
        };

        var primary = cycles
            .Where(c => c.UserId == userId && IsPrimaryCycle(c))
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();

        var incompleteForUser = cycles.Where(c => c.UserId == userId && !c.CycleCompleted).ToList();

        // Forgive emergency/payback segments first and restore primary caps before completing the primary.
        // Primaries may also have UsesSegmentCap after a split (reduced remaining cycle); those are not segments.
        foreach (var segment in incompleteForUser.Where(IsBoundSegment))
        {
            var forgivenRemainder = Math.Max(0m, segment.CycleCapAtStart - segment.CycleReceived);
            if (primary is not null && forgivenRemainder > 0m)
            {
                EmergencySplitService.RestoreSegmentCap(
                    primary,
                    forgivenRemainder,
                    emergencyCapacity,
                    isMember);
            }

            segment.CycleCompleted = true;
            segment.CycleCompletedAt ??= DateTime.UtcNow;
            segment.HasCycleStarted = false;
        }

        foreach (var cycle in incompleteForUser.Where(c => !IsBoundSegment(c)))
        {
            cycle.CycleCompleted = true;
            cycle.CycleCompletedAt ??= DateTime.UtcNow;
            cycle.HasCycleStarted = false;
        }

        await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
        await TryEndSeasonAsync(crew, cancellationToken);
    }

    public async Task EnsureMemberInActiveSeasonAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default)
    {
        if (membership.IsInSeason)
        {
            return;
        }

        if (await TryMarkInSeasonFromExistingEntriesAsync(crewId, membership, cancellationToken))
        {
            return;
        }

        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted)
        {
            return;
        }

        await JoinActiveSeasonAsync(crew, membership, cancellationToken);
    }

    public async Task<bool> TryMarkInSeasonFromExistingEntriesAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default)
    {
        if (membership.IsInSeason)
        {
            return false;
        }

        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || crew.CurrentSeasonStartDate is not DateTime seasonStart)
        {
            return false;
        }

        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crewId, seasonStart, cancellationToken);
        if (!cycles.Any(c => c.UserId == membership.UserId))
        {
            return false;
        }

        membership.IsInSeason = true;
        membership.IsSeasonReady = true;
        membership.GivingSeasonJoinedAt ??= seasonStart;
        return true;
    }

    public async Task EnsurePrimarySeasonCycleExistsAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted)
        {
            return;
        }

        await EnsureCurrentSeasonPrimaryCycleAsync(crew, membership, cancellationToken);
    }

    public async Task ApplyAidSeasonAccountingAsync(
        int crewId,
        CrewMembership membership,
        AidSeasonAccountingDto accounting,
        bool persistAsDraftWhenNoSeason,
        CancellationToken cancellationToken = default) =>
        await ApplyAidSeasonAccountingAsync(
            crewId,
            membership,
            accounting,
            persistAsDraftWhenNoSeason,
            refreshCycleLocks: true,
            cancellationToken);

    private async Task ApplyAidSeasonAccountingAsync(
        int crewId,
        CrewMembership membership,
        AidSeasonAccountingDto accounting,
        bool persistAsDraftWhenNoSeason,
        bool refreshCycleLocks,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accounting);

        membership.AutoJoinSeasonOnStart = accounting.AutoJoinSeasonOnStart;

        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null)
        {
            return;
        }

        if (!crew.SeasonStarted || crew.CurrentSeasonStartDate is null)
        {
            if (persistAsDraftWhenNoSeason)
            {
                membership.AidStatDraftJson = AidStatDraftSerializer.Serialize(accounting);
            }

            return;
        }

        await EnsureCurrentSeasonPrimaryCycleAsync(crew, membership, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var cycle = await mutualAidRepository.GetPrimarySeasonCycleAsync(
            crewId,
            membership.UserId,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken);
        if (cycle is null)
        {
            return;
        }

        var isFinancialMember = await IsFinancialMemberAsync(
            membership.UserId,
            crewId,
            membership,
            cancellationToken);

        var cycleReceived = Math.Max(0m, accounting.CycleReceived);
        cycle.CycleReceived = cycleReceived;
        cycle.HasCycleStarted = accounting.HasActiveCycle;

        if (accounting.CycleCap is decimal cycleCap && cycleCap >= 0m)
        {
            // Pin a custom total so reception order / gifts use accountant-set target.
            cycle.UsesSegmentCap = true;
            cycle.CycleCapAtStart = cycleCap;
            cycle.CapIsProvisional = false;
        }

        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            cycle,
            isFinancialMember,
            crew.SeasonMemberCycleCap,
            crew.SeasonNonMemberCycleCap);

        if (accounting.ReceptionOrder is int receptionOrder1Based && receptionOrder1Based > 0)
        {
            await ReorderPrimaryCycleAsync(
                crew,
                cycle,
                Math.Max(0, receptionOrder1Based - 1),
                cancellationToken);
        }
        else if (accounting.HasActiveCycle)
        {
            // Active draft cycles are pulled to the front; season-start finalize
            // packs all actives ahead of priority-ordered peers.
            await ReorderPrimaryCycleAsync(crew, cycle, desiredZeroBasedPosition: 0, cancellationToken);
        }

        await ApplySurvivalThresholdDraftsAsync(
            crew,
            membership.UserId,
            accounting,
            cancellationToken);

        var thresholds = await mutualAidRepository.GetThresholdsForUserAsync(
            crewId,
            membership.UserId,
            cancellationToken);
        var survivalReceived = thresholds.Sum(t => t.ReceivedAmount);
        cycle.SurvivalThresholdReceived = survivalReceived;
        cycle.TotalReceptionAmount = cycle.CycleReceived + survivalReceived;

        var utcNow = DateTime.UtcNow;
        if (MutualAidCalculationService.IsCycleSatisfied(cycle, effectiveCap))
        {
            cycle.CycleCompleted = true;
            cycle.CycleCompletedAt ??= utcNow;
            cycle.CycleCapAtCompletion = effectiveCap > 0m ? effectiveCap : cycle.CycleCapAtStart;
        }
        else
        {
            cycle.CycleCompleted = false;
            cycle.CycleCompletedAt = null;
        }

        membership.AidStatDraftJson = null;
        if (refreshCycleLocks)
        {
            await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
        }
    }

    private async Task ReorderPrimaryCycleAsync(
        Crew crew,
        SeasonCycle target,
        int desiredZeroBasedPosition,
        CancellationToken cancellationToken)
    {
        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken))
            .Where(IsPrimaryCycle)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();

        cycles.RemoveAll(c => c.Id == target.Id);
        var insertAt = Math.Clamp(desiredZeroBasedPosition, 0, cycles.Count);
        cycles.Insert(insertAt, target);

        for (var i = 0; i < cycles.Count; i++)
        {
            cycles[i].ReceptionOrderPosition = i;
        }
    }

    private async Task ApplySurvivalThresholdDraftsAsync(
        Crew crew,
        int userId,
        AidSeasonAccountingDto accounting,
        CancellationToken cancellationToken)
    {
        var existing = (await mutualAidRepository.GetThresholdsForUserAsync(
            crew.Id,
            userId,
            cancellationToken)).ToList();
        var existingById = existing.ToDictionary(t => t.Id);

        foreach (var removeId in accounting.RemovedThresholdIds.Distinct())
        {
            if (existingById.TryGetValue(removeId, out var toRemove))
            {
                mutualAidRepository.RemoveThreshold(toRemove);
                existingById.Remove(removeId);
            }
        }

        var now = DateTime.UtcNow;
        var nextPosition = await mutualAidRepository.GetNextThresholdOrderPositionAsync(crew.Id, cancellationToken);
        var orderedDrafts = accounting.SurvivalThresholds
            .OrderBy(t => t.Order <= 0 ? int.MaxValue : t.Order)
            .ThenBy(t => t.Id ?? int.MaxValue)
            .ToList();
        // Unique (CrewId, UserId, Year, Month): each draft in one apply claims a distinct month.
        var assignedMonths = new HashSet<(int Year, int Month)>();

        foreach (var draft in orderedDrafts)
        {
            var remaining = Math.Max(0m, draft.AmountRemaining);
            MonthlySurvivalThreshold? row = null;
            if (draft.Id is int id && existingById.TryGetValue(id, out var existingRow))
            {
                row = existingRow;
            }
            else
            {
                // Prefer the current-month auto row if it has not already been claimed this pass.
                row = existingById.Values.FirstOrDefault(t =>
                    t.Year == now.Year
                    && t.Month == now.Month
                    && !assignedMonths.Contains((t.Year, t.Month)));
            }

            if (row is not null)
            {
                var thresholdAmount = draft.ThresholdAmount > 0m
                    ? draft.ThresholdAmount
                    : Math.Max(row.ThresholdAmount, remaining);
                var received = Math.Clamp(thresholdAmount - remaining, 0m, thresholdAmount);
                var willBeActive = thresholdAmount > 0m && received < thresholdAmount;
                if (willBeActive && row.Satisfied)
                {
                    var otherActive = existingById.Values.Count(t => !t.Satisfied && t.Id != row.Id);
                    if (otherActive >= MaxActiveSurvivalThresholdsPerUser)
                    {
                        // Cap stacking: do not reopen a satisfied row as a third active threshold.
                        // Cycles are separate and do not count toward this limit.
                        continue;
                    }
                }

                if (TryGetExplicitThresholdMonth(draft, out var editYear, out var editMonth)
                    && (row.Year != editYear || row.Month != editMonth))
                {
                    if (assignedMonths.Contains((editYear, editMonth))
                        || existingById.Values.Any(t =>
                            t.Id != row.Id && t.Year == editYear && t.Month == editMonth))
                    {
                        continue;
                    }

                    assignedMonths.Remove((row.Year, row.Month));
                    row.Year = editYear;
                    row.Month = editMonth;
                }

                row.ThresholdAmount = thresholdAmount;
                row.ReceivedAmount = received;
                row.IsCustomAmount = true;
            }
            else
            {
                var thresholdAmount = draft.ThresholdAmount > 0m ? draft.ThresholdAmount : remaining;
                if (thresholdAmount <= 0m)
                {
                    continue;
                }

                var received = Math.Clamp(thresholdAmount - remaining, 0m, thresholdAmount);
                var willBeActive = received < thresholdAmount;
                var activeCount = existingById.Values.Count(t => !t.Satisfied);
                if (willBeActive && activeCount >= MaxActiveSurvivalThresholdsPerUser)
                {
                    // Cap stacking: do not open a third concurrent survival threshold.
                    // Cycles are separate and do not count toward this limit.
                    continue;
                }

                int year;
                int month;
                if (TryGetExplicitThresholdMonth(draft, out year, out month))
                {
                    if (assignedMonths.Contains((year, month))
                        || existingById.Values.Any(t => t.Year == year && t.Month == month))
                    {
                        continue;
                    }
                }
                else
                {
                    (year, month) = AllocateFreeThresholdMonth(
                        now.Year,
                        now.Month,
                        existingById.Values,
                        assignedMonths);
                }

                row = new MonthlySurvivalThreshold
                {
                    CrewId = crew.Id,
                    UserId = userId,
                    Year = year,
                    Month = month,
                    ThresholdAmount = thresholdAmount,
                    ReceivedAmount = received,
                    ReceptionOrderPosition = nextPosition,
                    IsCustomAmount = true
                };
                await mutualAidRepository.AddThresholdAsync(row, cancellationToken);
                if (row.Id != 0)
                {
                    existingById[row.Id] = row;
                }
            }

            assignedMonths.Add((row.Year, row.Month));

            // Absolute crew-wide order from the editor (1-based → 0-based position).
            row.ReceptionOrderPosition = draft.Order > 0
                ? Math.Max(0, draft.Order - 1)
                : nextPosition++;
            row.Satisfied = row.ReceivedAmount >= row.ThresholdAmount;
        }
    }

    /// <summary>
    /// Picks the newest calendar month at or before <paramref name="startYear"/>/<paramref name="startMonth"/>
    /// that is not already used by an existing or newly assigned threshold row.
    /// </summary>
    private static (int Year, int Month) AllocateFreeThresholdMonth(
        int startYear,
        int startMonth,
        IEnumerable<MonthlySurvivalThreshold> existingRows,
        ISet<(int Year, int Month)> assignedMonths)
    {
        var occupied = existingRows
            .Select(t => (t.Year, t.Month))
            .Concat(assignedMonths)
            .ToHashSet();

        var year = startYear;
        var month = startMonth;
        for (var i = 0; i < 120; i++)
        {
            if (!occupied.Contains((year, month)))
            {
                return (year, month);
            }

            month--;
            if (month < 1)
            {
                month = 12;
                year--;
            }
        }

        return (startYear, startMonth);
    }

    private static bool TryGetExplicitThresholdMonth(
        AidSurvivalThresholdDraftDto draft,
        out int year,
        out int month)
    {
        if (draft.Year is int y && draft.Month is int m && y is >= 2000 and <= 2100 && m is >= 1 and <= 12)
        {
            year = y;
            month = m;
            return true;
        }

        year = 0;
        month = 0;
        return false;
    }


    private static int GetInsertPositionForNewCycle(
        IReadOnlyList<SeasonCycle> cycles,
        decimal priorityScore)
    {
        var (leader, runnerUp) = FindLockedLeaderAndRunnerUp(cycles);
        var minAllowed = GetMinInsertPosition(leader, runnerUp);
        if (cycles.Count == 0)
        {
            return minAllowed;
        }

        var target = cycles
            .Where(c => IsPrimaryCycle(c) && !c.CycleCompleted && c.PriorityScoreAtSeasonStart < priorityScore)
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();

        if (target is null)
        {
            return Math.Max(cycles.Max(c => c.ReceptionOrderPosition) + 1, minAllowed);
        }

        return Math.Max(target.ReceptionOrderPosition, minAllowed);
    }

    private async Task ReopenPrimaryIfUnsatisfiedAsync(
        Crew crew,
        CrewMembership membership,
        SeasonCycle primary,
        CancellationToken cancellationToken)
    {
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var isMember = await IsFinancialMemberAsync(membership.UserId, crew.Id, membership, cancellationToken);
        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            primary,
            isMember,
            GetEffectiveCycleCap(true, crew, capacityContext),
            GetEffectiveCycleCap(false, crew, capacityContext));
        if (primary.CycleReceived >= effectiveCap)
        {
            return;
        }

        primary.CycleCompleted = false;
        primary.CycleCompletedAt = null;
        primary.PriorityScoreAtSeasonStart = membership.CurrentPriorityScore;
    }

    private async Task InitializeSeasonStateAsync(
        Crew crew,
        IReadOnlyList<CrewMembership> participants,
        CancellationToken cancellationToken)
    {
        foreach (var member in participants)
        {
            member.PercentBonus = MutualAidCalculationService.GetSacrificePercentBonus(
                member.EmergencySacrificesThisSeason);

            member.EmergencySacrificesThisSeason = 0;
        }

        // Use the in-memory participant list — GetSeasonContributionMembersAsync is AsNoTracking and
        // would still see pre-save IsInSeason=false, falling back to ready-only (excluding auto-join).
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken, participants);
        crew.SeasonMemberCycleCap = capacityContext.MemberCycleCap;
        crew.SeasonNonMemberCycleCap = capacityContext.NonMemberCycleCap;

        var ordered = new List<(CrewMembership Member, decimal Score)>();
        var priorityScores = await GetGivingPriorityScoresForMembersAsync(participants, cancellationToken: cancellationToken);
        var financialMembers = await BuildFinancialMemberStatusAsync(crew, participants, cancellationToken);
        foreach (var member in participants)
        {
            var score = priorityScores.GetValueOrDefault(member.UserId);
            member.CurrentPriorityScore = score;
            ordered.Add((member, score));
        }

        ordered = ordered.OrderByDescending(x => x.Score).ToList();
        var position = 0;
        foreach (var (member, score) in ordered)
        {
            var inNeed = member.User?.InNeedOfAid != false;
            var isMember = financialMembers.GetValueOrDefault(member.UserId, false);
            var cycleCap = isMember ? capacityContext.MemberCycleCap : capacityContext.NonMemberCycleCap;
            var now = DateTime.UtcNow;

            await mutualAidRepository.AddSeasonCycleAsync(new SeasonCycle
            {
                CrewId = crew.Id,
                UserId = member.UserId,
                SeasonStartDate = crew.CurrentSeasonStartDate!.Value,
                CycleCapAtStart = cycleCap,
                TotalReceptionAmount = 0m,
                SurvivalThresholdReceived = 0m,
                CycleReceived = 0m,
                // Non-needers still get a primary row so season accounting is complete from day one.
                CycleCompleted = !inNeed,
                CycleCompletedAt = inNeed ? null : now,
                PriorityScoreAtSeasonStart = score,
                ReceptionOrderPosition = position++,
                HasCycleStarted = false
            }, cancellationToken);
        }

        crew.NextSeasonStartDate = crew.CurrentSeasonStartDate!.Value.AddTicks(1);
        crew.FollowingSeasonStartDate = crew.NextSeasonStartDate.Value.AddTicks(1);

        foreach (var futureStart in new[] { crew.NextSeasonStartDate.Value, crew.FollowingSeasonStartDate.Value })
        {
            position = 0;
            foreach (var (member, score) in ordered)
            {
                await mutualAidRepository.AddSeasonCycleAsync(new SeasonCycle
                {
                    CrewId = crew.Id,
                    UserId = member.UserId,
                    SeasonStartDate = futureStart,
                    CycleCapAtStart = 0m,
                    CapIsProvisional = true,
                    SplitReservedAmount = 0m,
                    TotalReceptionAmount = 0m,
                    SurvivalThresholdReceived = 0m,
                    CycleReceived = 0m,
                    CycleCompleted = false,
                    PriorityScoreAtSeasonStart = score,
                    ReceptionOrderPosition = position++,
                    HasCycleStarted = false
                }, cancellationToken);
            }
        }

        await TryCreateCurrentMonthThresholdsAsync(crew, cancellationToken);

        foreach (var member in participants)
        {
            var draft = AidStatDraftSerializer.Deserialize(member.AidStatDraftJson);
            if (draft is null)
            {
                continue;
            }

            await ApplyAidSeasonAccountingAsync(
                crew.Id,
                member,
                draft,
                persistAsDraftWhenNoSeason: false,
                refreshCycleLocks: false,
                cancellationToken);
        }

        await FinalizeSeasonStartCycleLocksFromDraftsAsync(crew, cancellationToken);
    }

    /// <summary>
    /// After aid-stat drafts apply: pack draft-active cycles to the front of reception order,
    /// keep up to two started (leader + runner-up), and only then fall back to priority-based
    /// activation when no draft marked an active cycle.
    /// </summary>
    private async Task FinalizeSeasonStartCycleLocksFromDraftsAsync(
        Crew crew,
        CancellationToken cancellationToken)
    {
        if (!crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken))
            .Where(IsPrimaryCycle)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();

        var incomplete = cycles.Where(c => !c.CycleCompleted).ToList();
        var completed = cycles.Where(c => c.CycleCompleted).ToList();
        var draftActives = incomplete.Where(c => c.HasCycleStarted).ToList();
        var unlocked = incomplete.Where(c => !c.HasCycleStarted).ToList();

        var reordered = draftActives.Concat(unlocked).Concat(completed).ToList();
        for (var i = 0; i < reordered.Count; i++)
        {
            reordered[i].ReceptionOrderPosition = i;
        }

        // Cap started flags to leader + runner-up among draft actives before refresh.
        for (var i = 0; i < draftActives.Count; i++)
        {
            draftActives[i].HasCycleStarted = i < 2;
        }

        await RefreshHasCycleStartedForCrewAsync(crew, cancellationToken);
    }

    private async Task TryCreateCurrentMonthThresholdsAsync(Crew crew, CancellationToken cancellationToken)
    {
        if (!crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var now = DateTime.UtcNow;
        await CreateMonthlyThresholdsForMonthAsync(crew, now.Year, now.Month, cancellationToken);
        await EnsureMonthlyCatchUpSnapshotsAsync(crew, now.Year, now.Month, cancellationToken);
    }

    private async Task EnsureMonthlyCatchUpSnapshotsAsync(
        Crew crew,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        if (crew.CatchUpSnapshotYear == year && crew.CatchUpSnapshotMonth == month)
        {
            return;
        }

        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken)).ToList();
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
        var memberStatus = await BuildFinancialMemberStatusAsync(crew, participants, cancellationToken);

        var effectiveMemberCap = GetEffectiveCycleCap(true, crew, capacityContext);
        var effectiveNonMemberCap = GetEffectiveCycleCap(false, crew, capacityContext);

        foreach (var cycle in cycles.Where(c => c.CycleCompleted && IsPrimaryCycle(c) && !c.UsesSegmentCap))
        {
            if (cycle.User?.InNeedOfAid == false)
            {
                cycle.CatchUpVisible = false;
                cycle.CatchUpCapAtSnapshot = 0m;
                continue;
            }

            var isMember = memberStatus.GetValueOrDefault(cycle.UserId, false);
            var cap = EmergencySplitService.ResolveSegmentCap(
                cycle,
                isMember,
                effectiveMemberCap,
                effectiveNonMemberCap);
            cycle.CatchUpVisible = cap > cycle.CycleReceived;
            cycle.CatchUpCapAtSnapshot = cap;
        }

        crew.CatchUpSnapshotYear = year;
        crew.CatchUpSnapshotMonth = month;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task CreateMonthlyThresholdsForMonthAsync(
        Crew crew,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        if (!AreSurvivalThresholdsEnabled(crew))
        {
            return;
        }

        var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var survivalAmount = capacityContext.SurvivalThresholdAmount;

        // Refresh never rewrites ReceptionOrderPosition on existing open thresholds.
        // New rows are appended after the current queue, preserving prior relative order
        // among returning recipients (not live priority score).
        var openThresholds = await mutualAidRepository.GetUnsatisfiedThresholdsAsync(crew.Id, cancellationToken);
        var priorOrderByUser = openThresholds
            .GroupBy(t => t.UserId)
            .ToDictionary(g => g.Key, g => g.Min(t => t.ReceptionOrderPosition));

        var eligibleRecipients = participants
            .Where(IsSurvivalThresholdEligible)
            .OrderBy(m => priorOrderByUser.GetValueOrDefault(m.UserId, int.MaxValue))
            .ThenBy(m => m.UserId)
            .ToList();
        var eligibleUserIds = eligibleRecipients.Select(m => m.UserId).ToHashSet();

        var existingForMonth = await mutualAidRepository.GetThresholdsForMonthAsync(
            crew.Id,
            year,
            month,
            cancellationToken);
        // New calendar-month rows only — not mid-month reopens after gift/formula changes.
        var createdNewMonthRows = false;
        var changed = false;
        var removedThresholds = new HashSet<MonthlySurvivalThreshold>();

        foreach (var threshold in existingForMonth)
        {
            if (!eligibleUserIds.Contains(threshold.UserId))
            {
                // Accountant / reception-order editor custom rows must survive monthly refresh.
                if (threshold.IsCustomAmount)
                {
                    continue;
                }

                if (threshold.ReceivedAmount <= 0m && !threshold.Satisfied)
                {
                    mutualAidRepository.RemoveThreshold(threshold);
                    removedThresholds.Add(threshold);
                    changed = true;
                }
                else if (!threshold.Satisfied)
                {
                    threshold.Satisfied = true;
                    changed = true;
                }

                continue;
            }

            if (threshold.Satisfied || survivalAmount <= 0m)
            {
                continue;
            }

            // Preserve accountant / aid-stat custom amounts; only sync formula-driven rows.
            // Do not touch ReceptionOrderPosition here.
            if (!threshold.IsCustomAmount && threshold.ThresholdAmount != survivalAmount)
            {
                threshold.ThresholdAmount = survivalAmount;
                changed = true;
            }

            if (threshold.ReceivedAmount >= threshold.ThresholdAmount)
            {
                threshold.ReceivedAmount = threshold.ThresholdAmount;
                threshold.Satisfied = true;
                changed = true;
            }
        }

        if (survivalAmount > 0m)
        {
            // Normalize ALL open rows (not just this month) so stale "active" rows where
            // received already meets need do not block a legitimate monthly insert.
            // Season cycles never count toward this cap.
            var openThresholdsForCap = (await mutualAidRepository.GetUnsatisfiedThresholdsAsync(
                    crew.Id,
                    cancellationToken))
                .Where(threshold => !removedThresholds.Contains(threshold))
                .ToList();
            foreach (var threshold in openThresholdsForCap)
            {
                if (threshold.ThresholdAmount > 0m
                    && threshold.ReceivedAmount >= threshold.ThresholdAmount)
                {
                    threshold.ReceivedAmount = threshold.ThresholdAmount;
                    threshold.Satisfied = true;
                    changed = true;
                }
            }

            // Reopen inconsistent satisfied current-month rows (marked satisfied while still owed).
            foreach (var threshold in existingForMonth.Where(t =>
                         !removedThresholds.Contains(t)
                         && eligibleUserIds.Contains(t.UserId)
                         && t.Satisfied
                         && t.ReceivedAmount < t.ThresholdAmount))
            {
                threshold.Satisfied = false;
                changed = true;
                if (!openThresholdsForCap.Contains(threshold))
                {
                    openThresholdsForCap.Add(threshold);
                }
            }

            // Pending survival gifts already cover some open need in reception order. Those rows
            // should not consume the 2-active cap and block the new calendar month.
            var pendingCoveredThresholdIds = await GetPendingFullyCoveredSurvivalThresholdIdsAsync(
                crew,
                openThresholdsForCap.Where(t => !t.Satisfied).ToList(),
                cancellationToken);

            var activeCounts = openThresholdsForCap
                .Where(threshold => !threshold.Satisfied
                    && !pendingCoveredThresholdIds.Contains(threshold.Id))
                .GroupBy(t => t.UserId)
                .ToDictionary(g => g.Key, g => g.Count());

            // Unique (CrewId, UserId, Year, Month): any existing unsatisfied row for this month
            // blocks another insert. A fully satisfied same-month row is reused below when the
            // recipient still has room under the active cap (cannot insert a duplicate month).
            var usersWithOpenMonthThreshold = existingForMonth
                .Where(threshold => !removedThresholds.Contains(threshold) && !threshold.Satisfied)
                .Select(threshold => threshold.UserId)
                .ToHashSet();
            var satisfiedMonthByUser = existingForMonth
                .Where(threshold => !removedThresholds.Contains(threshold) && threshold.Satisfied)
                .GroupBy(threshold => threshold.UserId)
                .ToDictionary(g => g.Key, g => g.First());

            // Append only — never insert ahead of / between existing open thresholds.
            // Financial member vs non-member does not matter: NeedsSurvivalAid + in season.
            var position = await mutualAidRepository.GetNextThresholdOrderPositionAsync(crew.Id, cancellationToken);
            foreach (var member in eligibleRecipients)
            {
                if (usersWithOpenMonthThreshold.Contains(member.UserId))
                {
                    continue;
                }

                if (activeCounts.GetValueOrDefault(member.UserId) >= MaxActiveSurvivalThresholdsPerUser)
                {
                    // Already has two active survival thresholds — do not generate a third.
                    continue;
                }

                if (satisfiedMonthByUser.TryGetValue(member.UserId, out var satisfiedMonthRow))
                {
                    // Unique month index: reopen a fully paid same-month row only when formula need
                    // grew above what was already received; otherwise leave it satisfied.
                    if (satisfiedMonthRow.ReceivedAmount >= survivalAmount)
                    {
                        continue;
                    }

                    if (!satisfiedMonthRow.IsCustomAmount)
                    {
                        satisfiedMonthRow.ThresholdAmount = survivalAmount;
                    }

                    satisfiedMonthRow.Satisfied = false;
                    usersWithOpenMonthThreshold.Add(member.UserId);
                    activeCounts[member.UserId] = activeCounts.GetValueOrDefault(member.UserId) + 1;
                    // Reopen is a sync repair (e.g. capacity grew after a gift), not a monthly refresh.
                    changed = true;
                    continue;
                }

                await mutualAidRepository.AddThresholdAsync(new MonthlySurvivalThreshold
                {
                    CrewId = crew.Id,
                    UserId = member.UserId,
                    Year = year,
                    Month = month,
                    ThresholdAmount = survivalAmount,
                    ReceivedAmount = 0m,
                    ReceptionOrderPosition = position++,
                    Satisfied = false
                }, cancellationToken);
                usersWithOpenMonthThreshold.Add(member.UserId);
                activeCounts[member.UserId] = activeCounts.GetValueOrDefault(member.UserId) + 1;
                createdNewMonthRows = true;
                changed = true;
            }
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // Atomically claim the UTC month so concurrent gift verifies / activity sweeps
        // (e.g. mark-all-read → proposal timer → contribution refresh) cannot each announce.
        var claimedMonth = await mutualAidRepository.TryClaimSurvivalThresholdRefreshMonthAsync(
            crew.Id,
            year,
            month,
            cancellationToken);
        crew.SurvivalThresholdRefreshYear = year;
        crew.SurvivalThresholdRefreshMonth = month;

        // One crew-wide announcement per UTC month (winner of the claim that also inserted rows).
        if (!claimedMonth || !createdNewMonthRows)
        {
            return;
        }

        var monthStartUtc = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var alreadyAnnounced = await giftRepository.HasGiftOfTypeInUtcRangeAsync(
            crew.Id,
            GiftType.SurvivalThresholdsRefreshed,
            monthStartUtc,
            monthStartUtc.AddMonths(1),
            cancellationToken);
        if (alreadyAnnounced)
        {
            return;
        }

        var refreshedGift = await AddCelebratoryGiftLogEntryAndSaveAsync(
            crew,
            GiftType.SurvivalThresholdsRefreshed,
            actorUserId: crew.CreatedByUserId,
            cancellationToken);

        await notificationService.NotifyCrewAsync(
            crew.Id,
            NotificationKind.SurvivalThresholdsRefreshed,
            "Survival thresholds refreshed",
            "Survival thresholds have been refreshed for the new month.",
            GiftLogActionUrl(refreshedGift.Id),
            relatedEntityId: refreshedGift.Id,
            cancellationToken: cancellationToken);
    }

    private static bool IsSurvivalThresholdEligible(CrewMembership membership) =>
        membership.User.NeedsSurvivalAid;

    /// <summary>
    /// Threshold ids whose remaining verified need is fully covered by pending survival gifts.
    /// Used so monthly generation does not treat those rows as consuming the 2-active cap.
    /// </summary>
    private async Task<HashSet<int>> GetPendingFullyCoveredSurvivalThresholdIdsAsync(
        Crew crew,
        IReadOnlyList<MonthlySurvivalThreshold> openThresholds,
        CancellationToken cancellationToken)
    {
        if (openThresholds.Count == 0 || !crew.CurrentSeasonStartDate.HasValue)
        {
            return [];
        }

        var pendingCredits = await giftRepository.GetPendingReceptionCreditsAsync(
            crew.Id,
            crew.CurrentSeasonStartDate,
            cancellationToken);
        var pendingByThresholdId = new Dictionary<int, decimal>();
        var pendingUnscopedByUserId = new Dictionary<int, decimal>();
        foreach (var credit in pendingCredits.Where(c => c.IsSurvivalThreshold))
        {
            if (credit.MonthlySurvivalThresholdId.HasValue)
            {
                pendingByThresholdId[credit.MonthlySurvivalThresholdId.Value] =
                    pendingByThresholdId.GetValueOrDefault(credit.MonthlySurvivalThresholdId.Value)
                    + credit.Amount;
            }
            else
            {
                pendingUnscopedByUserId[credit.RecipientUserId] =
                    pendingUnscopedByUserId.GetValueOrDefault(credit.RecipientUserId) + credit.Amount;
            }
        }

        var covered = new HashSet<int>();
        var unscopedRemaining = new Dictionary<int, decimal>(pendingUnscopedByUserId);
        foreach (var threshold in openThresholds
                     .OrderBy(t => t.ReceptionOrderPosition)
                     .ThenBy(t => t.Year)
                     .ThenBy(t => t.Month)
                     .ThenBy(t => t.Id))
        {
            var verifiedNeed = Math.Max(0m, threshold.ThresholdAmount - threshold.ReceivedAmount);
            if (verifiedNeed <= 0m)
            {
                covered.Add(threshold.Id);
                continue;
            }

            var pending = pendingByThresholdId.GetValueOrDefault(threshold.Id);
            var unscoped = unscopedRemaining.GetValueOrDefault(threshold.UserId);
            if (unscoped > 0m && verifiedNeed > pending)
            {
                var appliedUnscoped = Math.Min(unscoped, verifiedNeed - pending);
                pending += appliedUnscoped;
                unscopedRemaining[threshold.UserId] = unscoped - appliedUnscoped;
            }

            if (pending >= verifiedNeed)
            {
                covered.Add(threshold.Id);
            }
        }

        return covered;
    }

    private Task ApplyToThresholdAsync(Gift gift, CancellationToken cancellationToken) =>
        ApplyToThresholdForUserAsync(gift, gift.RecipientUserId, cancellationToken);

    private async Task ApplyToThresholdForUserAsync(Gift gift, int userId, CancellationToken cancellationToken)
    {
        MonthlySurvivalThreshold? threshold = null;
        if (gift.MonthlySurvivalThresholdId.HasValue)
        {
            threshold = await mutualAidRepository.GetThresholdByIdAsync(
                gift.MonthlySurvivalThresholdId.Value,
                cancellationToken);
            if (threshold is not null
                && (threshold.CrewId != gift.CrewId
                    || threshold.UserId != userId
                    || threshold.Satisfied))
            {
                threshold = null;
            }
        }

        if (threshold is null)
        {
            var thresholds = await mutualAidRepository.GetUnsatisfiedThresholdsAsync(gift.CrewId, cancellationToken);
            threshold = thresholds.FirstOrDefault(t => t.UserId == userId);
        }

        if (threshold is null)
        {
            return;
        }

        threshold.ReceivedAmount += gift.Amount;
        if (threshold.ReceivedAmount >= threshold.ThresholdAmount)
        {
            threshold.Satisfied = true;
            threshold.ReceivedAmount = threshold.ThresholdAmount;
        }
    }

    private async Task ApplyCustomSurvivalOnlyAsync(
        Gift gift,
        int recipientUserId,
        Crew crew,
        CancellationToken cancellationToken)
    {
        var remaining = gift.Amount;

        if (AreSurvivalThresholdsEnabled(crew))
        {
            var thresholds = (await mutualAidRepository.GetUnsatisfiedThresholdsAsync(crew.Id, cancellationToken))
                .Where(t => t.UserId == recipientUserId)
                .OrderBy(t => t.Year)
                .ThenBy(t => t.Month)
                .ThenBy(t => t.ReceptionOrderPosition)
                .ToList();

            foreach (var threshold in thresholds)
            {
                if (remaining <= 0m)
                {
                    break;
                }

                var need = threshold.ThresholdAmount - threshold.ReceivedAmount;
                if (need <= 0m)
                {
                    continue;
                }

                var applied = Math.Min(remaining, need);
                threshold.ReceivedAmount += applied;
                remaining -= applied;
                if (threshold.ReceivedAmount >= threshold.ThresholdAmount)
                {
                    threshold.Satisfied = true;
                    threshold.ReceivedAmount = threshold.ThresholdAmount;
                }
            }
        }

        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken);
        var totalTarget = cycles
            .Where(c => c.UserId == recipientUserId && IsPrimaryCycle(c))
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault()
            ?? cycles.Where(c => c.UserId == recipientUserId).OrderBy(c => c.ReceptionOrderPosition).FirstOrDefault();
        if (totalTarget is not null)
        {
            totalTarget.TotalReceptionAmount += gift.Amount;
            totalTarget.SurvivalThresholdReceived += gift.Amount - remaining;
        }
    }

    private async Task ApplyCustomCycleOnlyAsync(
        Gift gift,
        int recipientUserId,
        Crew crew,
        CancellationToken cancellationToken)
    {
        SeasonCycle? target = null;
        if (gift.SeasonCycleId.HasValue)
        {
            // Look up by id across seasons — payback/emergency segments may sit on a future
            // package season, not only CurrentSeasonStartDate.
            target = await mutualAidRepository.GetSeasonCycleByIdAsync(
                gift.SeasonCycleId.Value,
                cancellationToken);
            if (target is null || target.UserId != recipientUserId)
            {
                throw new InvalidOperationException(
                    $"Gift {gift.Id} targets SeasonCycleId {gift.SeasonCycleId.Value}, which was not found for recipient {recipientUserId}.");
            }
        }
        else
        {
            var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
                crew.Id,
                crew.CurrentSeasonStartDate!.Value,
                cancellationToken);
            target = cycles
                .Where(c => c.UserId == recipientUserId && !c.CycleCompleted)
                .OrderByDescending(c => c.HasCycleStarted)
                .ThenBy(c => c.ReceptionOrderPosition)
                .FirstOrDefault();
        }

        if (target is null)
        {
            return;
        }

        target.TotalReceptionAmount += gift.Amount;

        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var membership = await membershipRepository.GetMembershipAsync(recipientUserId, crew.Id, cancellationToken);
        var isMember = membership is not null
            && await IsFinancialMemberAsync(recipientUserId, crew.Id, membership, cancellationToken);
        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            target,
            isMember,
            GetEffectiveCycleCap(true, crew, capacityContext),
            GetEffectiveCycleCap(false, crew, capacityContext));

        var room = Math.Max(0m, effectiveCap - target.CycleReceived);
        if (room <= 0m)
        {
            return;
        }

        var applied = Math.Min(gift.Amount, room);
        target.CycleReceived += applied;
        await CreditEmergencyRequestForSegmentReceptionAsync(gift, target, applied, cancellationToken);
        var newlyCompleted = TryMarkCycleCompleted(target, effectiveCap);
        if (newlyCompleted)
        {
            await AnnounceCycleCompletedAsync(crew, target, cancellationToken);
        }
    }

    private async Task ApplyCustomGiftWaterfallAsync(
        Gift gift,
        int recipientUserId,
        Crew crew,
        CancellationToken cancellationToken)
    {
        var remaining = gift.Amount;

        if (AreSurvivalThresholdsEnabled(crew))
        {
            var thresholds = (await mutualAidRepository.GetUnsatisfiedThresholdsAsync(crew.Id, cancellationToken))
                .Where(t => t.UserId == recipientUserId)
                .OrderBy(t => t.Year)
                .ThenBy(t => t.Month)
                .ThenBy(t => t.ReceptionOrderPosition)
                .ToList();

            foreach (var threshold in thresholds)
            {
                if (remaining <= 0)
                {
                    break;
                }

                var need = threshold.ThresholdAmount - threshold.ReceivedAmount;
                if (need <= 0)
                {
                    continue;
                }

                var applied = Math.Min(remaining, need);
                threshold.ReceivedAmount += applied;
                remaining -= applied;
                if (threshold.ReceivedAmount >= threshold.ThresholdAmount)
                {
                    threshold.Satisfied = true;
                    threshold.ReceivedAmount = threshold.ThresholdAmount;
                }
            }
        }

        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate!.Value,
            cancellationToken);
        var activeCycle = cycles
            .Where(c => c.UserId == recipientUserId && c.HasCycleStarted && !c.CycleCompleted)
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();

        var totalTarget = activeCycle
            ?? cycles
                .Where(c => c.UserId == recipientUserId && IsPrimaryCycle(c))
                .OrderBy(c => c.ReceptionOrderPosition)
                .FirstOrDefault()
            ?? cycles
                .Where(c => c.UserId == recipientUserId)
                .OrderBy(c => c.ReceptionOrderPosition)
                .FirstOrDefault();

        if (totalTarget is null)
        {
            return;
        }

        totalTarget.TotalReceptionAmount += gift.Amount;

        if (activeCycle is null || remaining <= 0)
        {
            return;
        }

        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var membership = await membershipRepository.GetMembershipAsync(recipientUserId, crew.Id, cancellationToken);
        var isMember = membership is not null
            && await IsFinancialMemberAsync(recipientUserId, crew.Id, membership, cancellationToken);
        var effectiveCap = EmergencySplitService.ResolveSegmentCap(
            activeCycle,
            isMember,
            GetEffectiveCycleCap(true, crew, capacityContext),
            GetEffectiveCycleCap(false, crew, capacityContext));

        var room = Math.Max(0m, effectiveCap - activeCycle.CycleReceived);
        if (room > 0)
        {
            var applied = Math.Min(remaining, room);
            activeCycle.CycleReceived += applied;
            await CreditEmergencyRequestForSegmentReceptionAsync(gift, activeCycle, applied, cancellationToken);
            var newlyCompleted = TryMarkCycleCompleted(activeCycle, effectiveCap);
            if (newlyCompleted)
            {
                await AnnounceCycleCompletedAsync(crew, activeCycle, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Queue gifts to emergency segments credit AmountReceived. Direct emergency custom gifts
    /// reconcile via EmergencyReconciliationService on confirm instead.
    /// </summary>
    private async Task CreditEmergencyRequestForSegmentReceptionAsync(
        Gift gift,
        SeasonCycle cycle,
        decimal amountAppliedToCycle,
        CancellationToken cancellationToken)
    {
        if (amountAppliedToCycle <= 0m
            || !cycle.EmergencyRequestId.HasValue
            || gift.EmergencyRequestId.HasValue)
        {
            return;
        }

        var emergencyRequestId = cycle.EmergencyRequestId.Value;
        gift.EmergencyRequestId = emergencyRequestId;

        var request = await emergencyRequestRepository.GetByIdWithDetailsAsync(
            emergencyRequestId,
            cancellationToken);
        if (request is null)
        {
            return;
        }

        EmergencyRequestAccounting.ApplyQueueFundedReceipt(request, cycle, amountAppliedToCycle);
    }

    /// <summary>Returns true when this call newly marks the cycle completed.</summary>
    private static bool TryMarkCycleCompleted(SeasonCycle cycle, decimal effectiveCap)
    {
        if (MutualAidCalculationService.IsCycleSatisfied(cycle, effectiveCap))
        {
            var newlyCompleted = !cycle.CycleCompleted;
            cycle.CycleCompleted = true;
            cycle.CycleCompletedAt ??= DateTime.UtcNow;
            cycle.CycleCapAtCompletion = effectiveCap;
            return newlyCompleted;
        }

        // Keep completed cycles completed so catch-up stays virtual via GetCatchUpAmount.
        if (cycle.CycleCompleted)
        {
            return false;
        }

        cycle.CycleCompleted = false;
        cycle.CycleCompletedAt = null;
        return false;
    }

    private async Task AnnounceCycleCompletedAsync(
        Crew crew,
        SeasonCycle cycle,
        CancellationToken cancellationToken)
    {
        if (!IsPrimaryCycle(cycle))
        {
            return;
        }

        var cycleGift = await AddCelebratoryGiftLogEntryAndSaveAsync(
            crew,
            GiftType.CycleCompleted,
            actorUserId: cycle.UserId,
            cancellationToken);

        try
        {
            await notificationService.NotifyCrewAsync(
                crew.Id,
                NotificationKind.NewCycle,
                "Cycle concluded",
                "A crewmate's reception cycle has concluded.",
                GiftLogActionUrl(cycleGift.Id),
                relatedEntityId: cycleGift.Id,
                excludeUserId: cycle.UserId,
                cancellationToken: cancellationToken);
        }
        catch
        {
            // Celebratory gift is already saved; notification failure must not undo reception.
        }
    }

    private static void UpdateCycleCompletion(SeasonCycle cycle, decimal effectiveCap)
    {
        _ = TryMarkCycleCompleted(cycle, effectiveCap);
    }

    private async Task TryEndSeasonAsync(Crew crew, CancellationToken cancellationToken, bool force = false)
    {
        if (!crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crew.Id, crew.CurrentSeasonStartDate.Value, cancellationToken);
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var effectiveMemberCap = GetEffectiveCycleCap(true, crew, capacityContext);
        var effectiveNonMemberCap = GetEffectiveCycleCap(false, crew, capacityContext);

        if (!force)
        {
            var allComplete = true;
            var participants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
            var activeMemberIds = (await membershipRepository.GetActiveMembersByCrewIdAsync(crew.Id, cancellationToken))
                .Select(m => m.UserId)
                .ToHashSet();
            var memberStatus = await BuildFinancialMemberStatusAsync(crew, participants, cancellationToken);

            foreach (var cycle in cycles)
            {
                // Left/banned members' leftover rows must not stall season roll-forward.
                if (!activeMemberIds.Contains(cycle.UserId))
                {
                    continue;
                }

                if (cycle.User?.InNeedOfAid == false)
                {
                    continue;
                }

                var isMember = memberStatus.GetValueOrDefault(cycle.UserId, false);
                var cap = EmergencySplitService.ResolveSegmentCap(
                    cycle,
                    isMember,
                    effectiveMemberCap,
                    effectiveNonMemberCap);
                if (!MutualAidCalculationService.IsCycleSatisfied(cycle, cap))
                {
                    allComplete = false;
                    break;
                }
            }

            if (!allComplete)
            {
                return;
            }
        }

        await EnsureNextSeasonCyclesAsync(crew.Id, cancellationToken);
        crew = await mutualAidRepository.GetCrewAsync(crew.Id, cancellationToken) ?? crew;
        if (!crew.NextSeasonStartDate.HasValue)
        {
            return;
        }

        var promotedSeasonStart = crew.NextSeasonStartDate.Value;
        var nextParticipants = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);

        foreach (var member in nextParticipants)
        {
            member.PercentBonus = MutualAidCalculationService.GetSacrificePercentBonus(
                member.EmergencySacrificesThisSeason);

            member.EmergencySacrificesThisSeason = 0;
        }

        var capacityContextForNext = await BuildCapacityContextAsync(crew, cancellationToken);
        crew.SeasonMemberCycleCap = capacityContextForNext.MemberCycleCap;
        crew.SeasonNonMemberCycleCap = capacityContextForNext.NonMemberCycleCap;

        var promotedCycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            promotedSeasonStart,
            cancellationToken)).ToList();

        var scored = new List<(CrewMembership Member, decimal Score)>();
        var priorityScores = await GetGivingPriorityScoresForMembersAsync(
            nextParticipants,
            seasonStartAnchor: promotedSeasonStart,
            cancellationToken: cancellationToken);
        var financialMembers = await BuildFinancialMemberStatusAsync(crew, nextParticipants, cancellationToken);
        foreach (var member in nextParticipants)
        {
            // Score against the season being promoted into so first-season estimate seeding
            // does not apply once a prior season start date already exists.
            var score = priorityScores.GetValueOrDefault(member.UserId);
            member.CurrentPriorityScore = score;
            scored.Add((member, score));
        }

        scored = scored.OrderByDescending(x => x.Score).ToList();
        var position = 0;
        var promoteNow = DateTime.UtcNow;
        foreach (var (member, score) in scored)
        {
            var inNeed = member.User?.InNeedOfAid != false;
            var isMember = financialMembers.GetValueOrDefault(member.UserId, false);
            var cycleCap = isMember ? capacityContextForNext.MemberCycleCap : capacityContextForNext.NonMemberCycleCap;
            var primary = promotedCycles.FirstOrDefault(c =>
                c.UserId == member.UserId && IsPrimaryCycle(c) && !c.CycleCompleted)
                ?? promotedCycles.FirstOrDefault(c => c.UserId == member.UserId && IsPrimaryCycle(c));

            if (primary is null)
            {
                var created = new SeasonCycle
                {
                    CrewId = crew.Id,
                    UserId = member.UserId,
                    SeasonStartDate = promotedSeasonStart,
                    CycleCapAtStart = cycleCap,
                    CapIsProvisional = false,
                    SplitReservedAmount = 0m,
                    TotalReceptionAmount = 0m,
                    SurvivalThresholdReceived = 0m,
                    CycleReceived = 0m,
                    CycleCompleted = !inNeed,
                    CycleCompletedAt = inNeed ? null : promoteNow,
                    PriorityScoreAtSeasonStart = score,
                    ReceptionOrderPosition = position++,
                    HasCycleStarted = false
                };
                await mutualAidRepository.AddSeasonCycleAsync(created, cancellationToken);
                promotedCycles.Add(created);
                continue;
            }

            LockPrimaryCapAtSeasonStart(primary, cycleCap);
            primary.PriorityScoreAtSeasonStart = score;
            primary.HasCycleStarted = false;
            if (!inNeed)
            {
                primary.CycleCompleted = true;
                primary.CycleCompletedAt ??= promoteNow;
            }

            if (!primary.CycleCompleted)
            {
                primary.ReceptionOrderPosition = position++;
            }
        }

        // Bound segments keep relative package order ahead of their primary.
        RewriteUnitPositionsPreservingPackages(promotedCycles);

        var previousFollowing = crew.FollowingSeasonStartDate;
        crew.CurrentSeasonStartDate = promotedSeasonStart;
        crew.NextSeasonStartDate = previousFollowing.HasValue && previousFollowing.Value > promotedSeasonStart
            ? previousFollowing.Value
            : promotedSeasonStart.AddTicks(1);
        crew.FollowingSeasonStartDate = crew.NextSeasonStartDate.Value.AddTicks(1);

        // Ensure next + following provisional queues exist after promotion.
        await EnsureSeasonCyclesForParticipantsAsync(
            crew,
            nextParticipants,
            crew.NextSeasonStartDate.Value,
            lockLeaderSlots: false,
            provisional: true,
            cancellationToken);
        await EnsureSeasonCyclesForParticipantsAsync(
            crew,
            nextParticipants,
            crew.FollowingSeasonStartDate.Value,
            lockLeaderSlots: false,
            provisional: true,
            cancellationToken);

        await TryCreateCurrentMonthThresholdsAsync(crew, cancellationToken);

        var seasonGift = await AddCelebratoryGiftLogEntryAndSaveAsync(
            crew,
            GiftType.SeasonStarted,
            actorUserId: crew.CreatedByUserId,
            cancellationToken);

        await notificationService.NotifyCrewAsync(
            crew.Id,
            NotificationKind.NewSeason,
            "New season",
            "A new mutual aid season has started.",
            GiftLogActionUrl(seasonGift.Id),
            relatedEntityId: seasonGift.Id,
            cancellationToken: cancellationToken);
    }

    private static void LockPrimaryCapAtSeasonStart(SeasonCycle primary, decimal frozenCap)
    {
        primary.CapIsProvisional = false;
        if (primary.UsesSegmentCap)
        {
            // Already carved into a locked remaining segment under prior rules.
            return;
        }

        primary.CycleCapAtStart = Math.Max(0m, frozenCap - primary.SplitReservedAmount);
        if (primary.CycleCapAtStart <= primary.CycleReceived)
        {
            primary.CycleCompleted = true;
            primary.CycleCompletedAt ??= DateTime.UtcNow;
        }
    }

    private static void RewriteUnitPositionsPreservingPackages(IReadOnlyList<SeasonCycle> cycles)
    {
        var incomplete = cycles
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();
        if (incomplete.Count == 0)
        {
            return;
        }

        var units = BuildIncompleteUnits(incomplete, cycles);
        units = units
            .OrderByDescending(u =>
            {
                var primary = u.LastOrDefault(IsPrimaryCycle);
                return primary?.PriorityScoreAtSeasonStart ?? u[0].PriorityScoreAtSeasonStart;
            })
            .ThenBy(u => u.Min(c => c.ReceptionOrderPosition))
            .ToList();

        var position = 0;
        foreach (var unit in units)
        {
            foreach (var cycle in unit.OrderBy(c => c.ReceptionOrderPosition))
            {
                cycle.ReceptionOrderPosition = position++;
            }
        }
    }

    private async Task RepositionCrewmateInReceptionOrderAsync(
        Crew crew,
        int userId,
        decimal newPriorityScore,
        CancellationToken cancellationToken)
    {
        await RepositionCrewmateInSeasonAsync(
            crew,
            userId,
            newPriorityScore,
            crew.CurrentSeasonStartDate!.Value,
            lockLeaderSlots: true,
            cancellationToken);

        if (crew.NextSeasonStartDate.HasValue)
        {
            await RepositionCrewmateInSeasonAsync(
                crew,
                userId,
                newPriorityScore,
                crew.NextSeasonStartDate.Value,
                lockLeaderSlots: false,
                cancellationToken);
        }

        if (crew.FollowingSeasonStartDate.HasValue)
        {
            await RepositionCrewmateInSeasonAsync(
                crew,
                userId,
                newPriorityScore,
                crew.FollowingSeasonStartDate.Value,
                lockLeaderSlots: false,
                cancellationToken);
        }

        // Active survival thresholds keep a stable ReceptionOrderPosition after creation.
        // They are only ordered when monthly thresholds refresh (append) or an
        // organizer/accountant saves Edit Reception Order — never on priority/profile updates.
    }

    private async Task RepositionCrewmateInSeasonAsync(
        Crew crew,
        int userId,
        decimal newPriorityScore,
        DateTime seasonStartDate,
        bool lockLeaderSlots,
        CancellationToken cancellationToken)
    {
        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            seasonStartDate,
            cancellationToken)).ToList();

        var affectedPrimary = cycles.FirstOrDefault(c =>
            c.UserId == userId && !c.CycleCompleted && IsPrimaryCycle(c));
        if (affectedPrimary is null)
        {
            return;
        }

        affectedPrimary.PriorityScoreAtSeasonStart = newPriorityScore;

        SeasonCycle? leader = null;
        SeasonCycle? runnerUp = null;
        if (lockLeaderSlots)
        {
            (leader, runnerUp) = FindLockedLeaderAndRunnerUp(cycles);
        }

        RepositionCycleUnit(cycles, affectedPrimary, newPriorityScore, leader, runnerUp);
    }

    private async Task EnsureSeasonCyclesForParticipantsAsync(
        Crew crew,
        IReadOnlyList<CrewMembership> participants,
        DateTime seasonStartDate,
        bool lockLeaderSlots,
        bool provisional,
        CancellationToken cancellationToken)
    {
        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            seasonStartDate,
            cancellationToken)).ToList();
        var capacityContext = await BuildCapacityContextAsync(crew, cancellationToken);
        var financialMembers = await BuildFinancialMemberStatusAsync(crew, participants, cancellationToken);
        var needingScore = participants
            .Where(member => member.CurrentPriorityScore == 0m
                && !cycles.Any(c => c.UserId == member.UserId && IsPrimaryCycle(c)))
            .ToList();
        var priorityScores = await GetGivingPriorityScoresForMembersAsync(
            needingScore,
            cancellationToken: cancellationToken);

        foreach (var member in participants)
        {
            var hasPrimary = cycles.Any(c =>
                c.UserId == member.UserId
                && IsPrimaryCycle(c));
            if (hasPrimary)
            {
                continue;
            }

            var score = member.CurrentPriorityScore;
            if (score == 0m)
            {
                score = priorityScores.GetValueOrDefault(member.UserId);
                member.CurrentPriorityScore = score;
            }

            var isMember = financialMembers.GetValueOrDefault(member.UserId, false);
            var cycleCap = provisional ? 0m : GetEffectiveCycleCap(isMember, crew, capacityContext);
            var insertPosition = lockLeaderSlots
                ? GetInsertPositionForNewCycle(cycles, score)
                : (cycles.Count == 0 ? 0 : cycles.Max(c => c.ReceptionOrderPosition) + 1);

            // For future-season inserts, place by priority among existing primaries.
            if (!lockLeaderSlots)
            {
                var target = cycles
                    .Where(c => IsPrimaryCycle(c) && !c.CycleCompleted && c.PriorityScoreAtSeasonStart < score)
                    .OrderBy(c => c.ReceptionOrderPosition)
                    .FirstOrDefault();
                insertPosition = target?.ReceptionOrderPosition
                    ?? (cycles.Count == 0 ? 0 : cycles.Max(c => c.ReceptionOrderPosition) + 1);
                foreach (var cycle in cycles.Where(c => c.ReceptionOrderPosition >= insertPosition))
                {
                    cycle.ReceptionOrderPosition++;
                }
            }

            var created = new SeasonCycle
            {
                CrewId = crew.Id,
                UserId = member.UserId,
                SeasonStartDate = seasonStartDate,
                CycleCapAtStart = cycleCap,
                CapIsProvisional = provisional,
                SplitReservedAmount = 0m,
                TotalReceptionAmount = 0m,
                SurvivalThresholdReceived = 0m,
                CycleReceived = 0m,
                CycleCompleted = false,
                PriorityScoreAtSeasonStart = score,
                ReceptionOrderPosition = insertPosition,
                HasCycleStarted = false
            };
            await mutualAidRepository.AddSeasonCycleAsync(created, cancellationToken);
            cycles.Add(created);
        }
    }

    private static void RepositionCycleUnit(
        IReadOnlyList<SeasonCycle> allCycles,
        SeasonCycle affectedPrimary,
        decimal newPriorityScore,
        SeasonCycle? leader,
        SeasonCycle? runnerUp)
    {
        if (leader is not null && GetUnitPrimary(leader, allCycles)?.Id == affectedPrimary.Id)
        {
            return;
        }

        var incomplete = allCycles
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();
        var units = BuildIncompleteUnits(incomplete, allCycles);
        if (units.Count <= 1)
        {
            return;
        }

        var affectedIndex = units.FindIndex(u => u.Any(c => c.Id == affectedPrimary.Id));
        if (affectedIndex < 0)
        {
            return;
        }

        var affectedUnit = units[affectedIndex];
        var withoutAffected = units.Where((_, i) => i != affectedIndex).ToList();

        var insertIndex = withoutAffected.Count;
        for (var i = 0; i < withoutAffected.Count; i++)
        {
            var otherPrimary = withoutAffected[i].LastOrDefault(IsPrimaryCycle);
            var otherScore = otherPrimary?.PriorityScoreAtSeasonStart
                ?? withoutAffected[i][0].PriorityScoreAtSeasonStart;
            if (otherScore < newPriorityScore)
            {
                insertIndex = i;
                break;
            }
        }

        var lockedUnitCount = 0;
        if (leader is not null)
        {
            lockedUnitCount = 1;
            if (runnerUp is not null
                && GetUnitPrimary(runnerUp, allCycles)?.Id != affectedPrimary.Id)
            {
                lockedUnitCount = 2;
            }
        }

        if (insertIndex < lockedUnitCount)
        {
            insertIndex = lockedUnitCount;
        }

        withoutAffected.Insert(insertIndex, affectedUnit);

        var position = incomplete.Min(c => c.ReceptionOrderPosition);
        foreach (var unit in withoutAffected)
        {
            foreach (var cycle in unit.OrderBy(c => c.ReceptionOrderPosition))
            {
                cycle.ReceptionOrderPosition = position++;
            }
        }
    }

    public async Task<decimal> GetCrewMonthlyGivingCapacityAsync(int crewId, CancellationToken cancellationToken = default)
    {
        var participants = await mutualAidRepository.GetSeasonContributionMembersAsync(crewId, cancellationToken);
        return await SumMonthlyGivingCapacityAsync(crewId, participants, cancellationToken);
    }

    /// <summary>
    /// Capacity for an explicit member set (e.g. season-start participants). Prefer this when
    /// <see cref="GetSeasonContributionMembersAsync"/> would still see pre-save DB state.
    /// </summary>
    private async Task<decimal> SumMonthlyGivingCapacityAsync(
        int crewId,
        IReadOnlyList<CrewMembership> participants,
        CancellationToken cancellationToken)
    {
        if (participants.Count == 0)
        {
            return 0m;
        }

        var utcNow = DateTime.UtcNow;
        var months = MutualAidCalculationService.GetPastThreeCalendarMonths(utcNow);
        var rangeStart = new DateTime(months[0].Year, months[0].Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var rangeEnd = rangeStart.AddMonths(3);
        var contributionsByUser = await mutualAidRepository.GetContributionsByMonthForCrewAsync(
            crewId,
            rangeStart,
            rangeEnd,
            includeLibraryOfThings: false,
            createdBeforeUtc: null,
            cancellationToken);

        var total = 0m;
        foreach (var participant in participants)
        {
            contributionsByUser.TryGetValue(participant.UserId, out var byMonth);
            byMonth ??= new Dictionary<(int Year, int Month), decimal>();
            total += MutualAidCalculationService.CalculateThreeMonthContributionAverage(
                months,
                byMonth,
                participant.GivingSeasonJoinedAt,
                participant.EstimatedMonthlyContribution ?? 0m);
        }

        return total;
    }

    private async Task<Dictionary<int, bool>> BuildFinancialMemberStatusAsync(
        Crew crew,
        IReadOnlyList<CrewMembership> seasonParticipants,
        CancellationToken cancellationToken)
    {
        var memberStatus = new Dictionary<int, bool>();
        if (seasonParticipants.Count == 0)
        {
            return memberStatus;
        }

        var utcNow = DateTime.UtcNow;
        var months = MutualAidCalculationService.GetPastThreeCalendarMonths(utcNow);
        var rangeStart = new DateTime(months[0].Year, months[0].Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var rangeEnd = rangeStart.AddMonths(3);
        var contributionsByUser = await mutualAidRepository.GetContributionsByMonthForCrewAsync(
            crew.Id,
            rangeStart,
            rangeEnd,
            includeLibraryOfThings: true,
            createdBeforeUtc: null,
            cancellationToken);
        var floor = crew.FinancialMembershipContributionFloor;

        foreach (var participant in seasonParticipants)
        {
            if (CrewRoleMapper.HasAnyRole(participant))
            {
                memberStatus[participant.UserId] = true;
                continue;
            }

            contributionsByUser.TryGetValue(participant.UserId, out var byMonth);
            byMonth ??= new Dictionary<(int Year, int Month), decimal>();
            var average = MutualAidCalculationService.CalculateThreeMonthContributionAverage(
                months,
                byMonth,
                participant.GivingSeasonJoinedAt,
                participant.EstimatedMonthlyContribution ?? 0m);
            memberStatus[participant.UserId] = floor <= 0m ? average > 0m : average >= floor;
        }

        return memberStatus;
    }

    public async Task<decimal> GetMonthlyContributionExcludingLotAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default)
    {
        var members = await mutualAidRepository.GetActiveMembersWithUsersAsync(crewId, cancellationToken);
        var membership = members.FirstOrDefault(m => m.UserId == userId);
        if (membership is null)
        {
            return 0m;
        }

        return await GetCrewmateMonthlyContributionAverageAsync(
            membership,
            DateTime.UtcNow,
            includeLibraryOfThings: false,
            createdBeforeUtc: null,
            cancellationToken);
    }

    public async Task<IReadOnlyList<int>> GetLockedCycleUserIdsAsync(
        int crewId,
        CancellationToken cancellationToken = default)
    {
        var crew = await mutualAidRepository.GetCrewAsync(crewId, cancellationToken);
        if (crew is null || !crew.SeasonStarted || !crew.CurrentSeasonStartDate.HasValue)
        {
            return Array.Empty<int>();
        }

        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken);
        var incomplete = cycles
            .Where(c => !c.CycleCompleted && c.User?.InNeedOfAid != false)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();
        var (leader, runnerUp) = FindLockedLeaderAndRunnerUp(incomplete);
        var ids = new List<int>();
        if (leader is not null)
        {
            ids.Add(leader.UserId);
        }

        if (runnerUp is not null && !ids.Contains(runnerUp.UserId))
        {
            ids.Add(runnerUp.UserId);
        }

        return ids;
    }

    private async Task<decimal> GetCrewmateMonthlyContributionAverageAsync(
        CrewMembership membership,
        DateTime utcNow,
        bool includeLibraryOfThings,
        DateTime? createdBeforeUtc,
        CancellationToken cancellationToken)
    {
        var months = MutualAidCalculationService.GetPastThreeCalendarMonths(utcNow);
        var rangeStart = new DateTime(months[0].Year, months[0].Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var rangeEnd = rangeStart.AddMonths(3);
        var byMonth = await mutualAidRepository.GetContributionsByMonthAsync(
            membership.UserId,
            membership.CrewId,
            rangeStart,
            rangeEnd,
            includeLibraryOfThings,
            createdBeforeUtc,
            cancellationToken);

        return MutualAidCalculationService.CalculateThreeMonthContributionAverage(
            months,
            byMonth,
            membership.GivingSeasonJoinedAt,
            membership.EstimatedMonthlyContribution ?? 0m);
    }

    private async Task<CapacityContext> BuildCapacityContextAsync(
        Crew crew,
        CancellationToken cancellationToken,
        IReadOnlyList<CrewMembership>? contributionMembers = null)
    {
        var totalContributions = contributionMembers is null
            ? await GetCrewMonthlyGivingCapacityAsync(crew.Id, cancellationToken)
            : await SumMonthlyGivingCapacityAsync(crew.Id, contributionMembers, cancellationToken);

        var thresholdRecipients = AreSurvivalThresholdsEnabled(crew)
            ? contributionMembers is null
                ? await mutualAidRepository.CountSeasonParticipantsNeedingSurvivalAidAsync(crew.Id, cancellationToken)
                : contributionMembers.Count(m => m.User?.NeedsSurvivalAid == true)
            : 0;
        var survivalThreshold = MutualAidCalculationService.GetSurvivalThresholdAmount(
            totalContributions,
            thresholdRecipients,
            crew.SurvivalThresholdContributionPercent);
        var memberCap = MutualAidCalculationService.GetMemberCycleCap(crew, totalContributions);
        var nonMemberCap = MutualAidCalculationService.GetNonMemberCycleCap(crew, totalContributions);

        return new CapacityContext
        {
            TotalMonthlyGivingCapacity = totalContributions,
            SurvivalThresholdAmount = survivalThreshold,
            MemberCycleCap = memberCap,
            NonMemberCycleCap = nonMemberCap
        };
    }

    private static decimal GetEffectiveCycleCap(bool isMember, Crew crew, CapacityContext capacityContext)
    {
        var currentCap = isMember ? capacityContext.MemberCycleCap : capacityContext.NonMemberCycleCap;
        var seasonStartCap = isMember ? crew.SeasonMemberCycleCap : crew.SeasonNonMemberCycleCap;

        if (seasonStartCap <= 0m)
        {
            return currentCap;
        }

        return isMember
            ? MutualAidCalculationService.GetEffectiveMemberCycleCap(seasonStartCap, currentCap)
            : MutualAidCalculationService.GetEffectiveNonMemberCycleCap(seasonStartCap, currentCap);
    }

    private async Task<decimal> GetEffectiveCycleCapForUserAsync(
        int userId,
        Crew crew,
        CapacityContext capacityContext,
        CancellationToken cancellationToken)
    {
        var members = await mutualAidRepository.GetSeasonParticipantsAsync(crew.Id, cancellationToken);
        var membership = members.FirstOrDefault(m => m.UserId == userId);
        if (membership is null)
        {
            return 0m;
        }

        var isMember = await IsFinancialMemberAsync(userId, crew.Id, membership, cancellationToken);
        return GetEffectiveCycleCap(isMember, crew, capacityContext);
    }

    private async Task RefreshHasCycleStartedForCrewAsync(Crew crew, CancellationToken cancellationToken)
    {
        if (!crew.CurrentSeasonStartDate.HasValue)
        {
            return;
        }

        var cycles = (await mutualAidRepository.GetSeasonCyclesAsync(
            crew.Id,
            crew.CurrentSeasonStartDate.Value,
            cancellationToken)).ToList();

        var activeMemberIds = (await membershipRepository.GetActiveMembersByCrewIdAsync(crew.Id, cancellationToken))
            .Select(m => m.UserId)
            .ToHashSet();

        // Repair: complete stale incompletes for people who already left so they cannot
        // keep HasCycleStarted / lock leadership forever.
        var repaired = false;
        foreach (var orphan in cycles.Where(c => !c.CycleCompleted && !activeMemberIds.Contains(c.UserId)))
        {
            orphan.CycleCompleted = true;
            orphan.CycleCompletedAt ??= DateTime.UtcNow;
            orphan.HasCycleStarted = false;
            orphan.CatchUpVisible = false;
            repaired = true;
        }

        if (repaired)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var incomplete = cycles
            .Where(c => !c.CycleCompleted && activeMemberIds.Contains(c.UserId))
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();

        await RefreshHasCycleStartedAsync(crew, incomplete, cancellationToken);
    }

    private async Task RefreshHasCycleStartedAsync(
        Crew crew,
        IReadOnlyList<SeasonCycle> incompleteOrdered,
        CancellationToken cancellationToken)
    {
        // Preserve draft/mid-season started cycles up to leader + runner-up (2).
        // Only when none are started do we activate the frontmost in-need cycle.
        var alreadyStarted = incompleteOrdered.Where(c => c.HasCycleStarted).ToList();
        HashSet<int> shouldStartIds;
        if (alreadyStarted.Count >= 2)
        {
            shouldStartIds = alreadyStarted.Take(2).Select(c => c.Id).ToHashSet();
        }
        else if (alreadyStarted.Count == 1)
        {
            shouldStartIds = [alreadyStarted[0].Id];
        }
        else
        {
            var frontmost = incompleteOrdered.FirstOrDefault(c => c.User?.InNeedOfAid != false);
            shouldStartIds = frontmost is null ? [] : [frontmost.Id];
        }

        var changed = false;

        foreach (var cycle in incompleteOrdered)
        {
            var shouldBeStarted = shouldStartIds.Contains(cycle.Id);
            if (cycle.HasCycleStarted == shouldBeStarted)
            {
                continue;
            }

            var newlyStarted = shouldBeStarted && !cycle.HasCycleStarted;
            cycle.HasCycleStarted = shouldBeStarted;
            changed = true;

            if (newlyStarted)
            {
                var cycleGift = await AddCelebratoryGiftLogEntryAndSaveAsync(
                    crew,
                    GiftType.CycleStarted,
                    actorUserId: cycle.UserId,
                    cancellationToken);

                try
                {
                    await notificationService.NotifyCrewAsync(
                        crew.Id,
                        NotificationKind.NewCycle,
                        "New cycle",
                        "A crewmate's reception cycle has started.",
                        GiftLogActionUrl(cycleGift.Id),
                        relatedEntityId: cycleGift.Id,
                        cancellationToken: cancellationToken);
                }
                catch
                {
                    // Cycle-started gift is already saved; notification failure must not undo reception.
                }
            }
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<SeasonCycle?> FindPrimaryCycleForUserAsync(
        int crewId,
        int userId,
        DateTime seasonStartDate,
        CancellationToken cancellationToken)
    {
        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crewId, seasonStartDate, cancellationToken);
        return cycles
            .Where(c => c.UserId == userId && IsPrimaryCycle(c))
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();
    }

    /// <summary>
    /// Earliest incomplete cycle for the user in reception order, including emergency/payback
    /// segments. Used when a gift has no SeasonCycleId so reception matches what the order shows.
    /// </summary>
    private async Task<SeasonCycle?> FindIncompleteCycleForUserAsync(
        int crewId,
        int userId,
        DateTime seasonStartDate,
        CancellationToken cancellationToken)
    {
        var cycles = await mutualAidRepository.GetSeasonCyclesAsync(crewId, seasonStartDate, cancellationToken);
        return cycles
            .Where(c => c.UserId == userId && !c.CycleCompleted)
            .OrderByDescending(c => c.HasCycleStarted)
            .ThenBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();
    }

    private static bool IsPrimaryCycle(SeasonCycle cycle) =>
        !cycle.EmergencyRequestId.HasValue && !cycle.EmergencySplitOfferId.HasValue;

    private static bool IsBoundSegment(SeasonCycle cycle) =>
        cycle.EmergencyRequestId.HasValue || cycle.EmergencySplitOfferId.HasValue;

    /// <summary>
    /// Groups incomplete cycles into reception packages.
    /// Bound emergency/payback segments attach only to their intended package primary
    /// (the next primary by position at creation time). If that primary was completed
    /// (full-cycle split or leave), bound segments stay as their own unit so they are
    /// not glued onto the next crewmate's cycle.
    /// </summary>
    private static List<List<SeasonCycle>> BuildIncompleteUnits(
        IReadOnlyList<SeasonCycle> incompleteOrdered,
        IReadOnlyList<SeasonCycle>? allSeasonCycles = null)
    {
        var packageLookup = allSeasonCycles ?? incompleteOrdered;
        var units = new List<List<SeasonCycle>>();
        var i = 0;
        while (i < incompleteOrdered.Count)
        {
            var unit = new List<SeasonCycle>();
            while (i < incompleteOrdered.Count && IsBoundSegment(incompleteOrdered[i]))
            {
                unit.Add(incompleteOrdered[i]);
                i++;
            }

            if (i < incompleteOrdered.Count && IsPrimaryCycle(incompleteOrdered[i]))
            {
                if (unit.Count == 0
                    || IsIntendedPackagePrimary(unit, incompleteOrdered[i], packageLookup))
                {
                    unit.Add(incompleteOrdered[i]);
                    i++;
                }
            }

            if (unit.Count > 0)
            {
                units.Add(unit);
            }
        }

        return units;
    }

    /// <summary>
    /// The package primary is the first primary that sits after the last bound segment
    /// by reception position (including completed zero leftovers). Attach only while
    /// that intended primary is still incomplete.
    /// </summary>
    private static bool IsIntendedPackagePrimary(
        IReadOnlyList<SeasonCycle> boundSegments,
        SeasonCycle candidatePrimary,
        IReadOnlyList<SeasonCycle> allSeasonCycles)
    {
        if (boundSegments.Count == 0)
        {
            return true;
        }

        var intended = FindIntendedPackagePrimary(boundSegments, allSeasonCycles);
        return intended is not null
            && !intended.CycleCompleted
            && intended.Id == candidatePrimary.Id;
    }

    private static SeasonCycle? FindCompletedIntendedPackagePrimary(
        IReadOnlyList<SeasonCycle> boundSegments,
        IReadOnlyList<SeasonCycle> allSeasonCycles)
    {
        var intended = FindIntendedPackagePrimary(boundSegments, allSeasonCycles);
        return intended is not null && intended.CycleCompleted ? intended : null;
    }

    private static SeasonCycle? FindIntendedPackagePrimary(
        IReadOnlyList<SeasonCycle> boundSegments,
        IReadOnlyList<SeasonCycle> allSeasonCycles)
    {
        if (boundSegments.Count == 0)
        {
            return null;
        }

        var lastBound = boundSegments
            .OrderByDescending(b => b.ReceptionOrderPosition)
            .First();
        return allSeasonCycles
            .Where(c => IsPrimaryCycle(c)
                && c.SeasonStartDate == lastBound.SeasonStartDate
                && c.ReceptionOrderPosition > lastBound.ReceptionOrderPosition)
            .OrderBy(c => c.ReceptionOrderPosition)
            .FirstOrDefault();
    }

    private static SeasonCycle? GetUnitPrimary(SeasonCycle cycleInUnit, IReadOnlyList<SeasonCycle> allCycles)
    {
        if (IsPrimaryCycle(cycleInUnit))
        {
            return cycleInUnit;
        }

        var incomplete = allCycles
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.ReceptionOrderPosition)
            .ToList();
        var units = BuildIncompleteUnits(incomplete, allCycles);
        var unit = units.FirstOrDefault(u => u.Any(c => c.Id == cycleInUnit.Id));
        if (unit is null)
        {
            return null;
        }

        return unit.LastOrDefault(IsPrimaryCycle) ?? unit[^1];
    }

    private static (SeasonCycle? Leader, SeasonCycle? RunnerUp) FindLockedLeaderAndRunnerUp(
        IReadOnlyList<SeasonCycle> cycles)
    {
        var incomplete = cycles
            .Where(c => !c.CycleCompleted)
            .OrderBy(c => c.SeasonStartDate)
            .ThenBy(c => c.ReceptionOrderPosition)
            .ToList();
        if (incomplete.Count == 0)
        {
            return (null, null);
        }

        var units = BuildIncompleteUnits(incomplete, cycles);
        if (units.Count == 0)
        {
            return (null, null);
        }

        var startedUnit = units.FirstOrDefault(u => u.Any(c => c.HasCycleStarted));
        var leaderUnit = startedUnit ?? units[0];
        var leaderPrimary = leaderUnit.LastOrDefault(IsPrimaryCycle) ?? leaderUnit[^1];

        SeasonCycle? runnerUp = null;
        var leaderIndex = units.FindIndex(u => u.Any(c => c.Id == leaderPrimary.Id));
        if (leaderIndex >= 0 && leaderIndex + 1 < units.Count)
        {
            var runnerUpUnit = units[leaderIndex + 1];
            runnerUp = runnerUpUnit.LastOrDefault(IsPrimaryCycle) ?? runnerUpUnit[^1];
        }

        return (leaderPrimary, runnerUp);
    }

    private static int GetMinInsertPosition(SeasonCycle? leader, SeasonCycle? runnerUp)
    {
        if (runnerUp is not null)
        {
            return runnerUp.ReceptionOrderPosition + 1;
        }

        if (leader is not null)
        {
            return leader.ReceptionOrderPosition + 1;
        }

        return 0;
    }

    private static bool AreSurvivalThresholdsEnabled(Crew crew) => crew.AllowSurvivalThresholds;

    /// <summary>Max concurrent unsatisfied survival-threshold rows per crewmate.</summary>
    public const int MaxActiveSurvivalThresholdsPerUser = 2;

    private async Task<Gift> AddCelebratoryGiftLogEntryAndSaveAsync(
        Crew crew,
        GiftType type,
        int actorUserId,
        CancellationToken cancellationToken)
    {
        var gift = new Gift
        {
            CrewId = crew.Id,
            GiverUserId = actorUserId,
            RecipientUserId = actorUserId,
            Type = type,
            Amount = 0m,
            CrewPaymentPlatformId = null,
            CreatedAt = DateTime.UtcNow,
            IsCustomGift = true,
            CountsTowardReception = false,
            CountsTowardContribution = false,
            ReceptionApplied = true,
            VerificationStatus = GiftVerificationStatus.Verified
        };
        await giftRepository.AddAsync(gift, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return gift;
    }

    private static string GiftLogActionUrl(int? highlightId) =>
        highlightId is > 0
            ? $"/app/crew/gift-log?highlightId={highlightId.Value}"
            : "/app/crew/gift-log";

    private sealed class CapacityContext
    {
        public decimal TotalMonthlyGivingCapacity { get; init; }
        public decimal SurvivalThresholdAmount { get; init; }
        public decimal MemberCycleCap { get; init; }
        public decimal NonMemberCycleCap { get; init; }
    }
}
