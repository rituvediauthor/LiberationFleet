using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Application.Features.Profile.Contracts;
using LiberationFleet.Server.Application.Services;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Profile.Queries.GetMyProfile;

public class GetMyProfileQueryHandler : IRequestHandler<GetMyProfileQuery, UserProfileDto?>
{
    private readonly IUserRepository _userRepository;
    private readonly IGiftRepository _giftRepository;
    private readonly ICrewMembershipRepository _membershipRepository;
    private readonly ICrewRepository _crewRepository;
    private readonly IMutualAidRepository _mutualAidRepository;
    private readonly IMutualAidService _mutualAidService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAppDonationRepository _donationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly LibraryPriorityTierService _priorityTierService;
    private readonly UserPaymentPlatformPortabilityService _paymentPlatformPortability;
    private readonly ISeaMonsterRepository _seaMonsters;

    public GetMyProfileQueryHandler(
        IUserRepository userRepository,
        IGiftRepository giftRepository,
        ICrewMembershipRepository membershipRepository,
        ICrewRepository crewRepository,
        IMutualAidRepository mutualAidRepository,
        IMutualAidService mutualAidService,
        ICurrentUserService currentUserService,
        IAppDonationRepository donationRepository,
        IUnitOfWork unitOfWork,
        LibraryPriorityTierService priorityTierService,
        UserPaymentPlatformPortabilityService paymentPlatformPortability,
        ISeaMonsterRepository seaMonsters)
    {
        _userRepository = userRepository;
        _giftRepository = giftRepository;
        _membershipRepository = membershipRepository;
        _crewRepository = crewRepository;
        _mutualAidRepository = mutualAidRepository;
        _mutualAidService = mutualAidService;
        _currentUserService = currentUserService;
        _donationRepository = donationRepository;
        _unitOfWork = unitOfWork;
        _priorityTierService = priorityTierService;
        _paymentPlatformPortability = paymentPlatformPortability;
        _seaMonsters = seaMonsters;
    }

    public async Task<UserProfileDto?> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId is null)
        {
            return null;
        }

        var user = await _userRepository.GetByIdWithProfileAsync(userId.Value, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var membership = await _membershipRepository.GetActiveMembershipAsync(userId.Value, cancellationToken);

        var isFinancialMember = false;
        var priorityScore = 0m;
        var giftStats = new CrewmateGiftStatsDto();
        var isSurvivalRecipient = false;
        var canToggleOff = true;
        var toggleThreshold = 0m;

        if (membership is not null)
        {
            await _paymentPlatformPortability.EnsureDefaultInPersonPlatformIfNeededAsync(
                userId.Value,
                membership.CrewId,
                cancellationToken);
            user = await _userRepository.GetByIdWithProfileAsync(userId.Value, cancellationToken);
            if (user is null)
            {
                return null;
            }

            var inNeedChanged = await CrewInNeedService.ApplyInNeedDefaultAsync(
                userId.Value,
                _userRepository,
                _giftRepository,
                _crewRepository,
                _membershipRepository,
                _unitOfWork,
                cancellationToken);
            if (inNeedChanged)
            {
                await _mutualAidService.OnInNeedOfAidChangedAsync(userId.Value, isInNeedOfAid: true, cancellationToken);
                user = await _userRepository.GetByIdWithProfileAsync(userId.Value, cancellationToken);
                if (user is null)
                {
                    return null;
                }
            }

            try
            {
                giftStats = await _giftRepository.GetCrewmateGiftStatsAsync(
                    userId.Value,
                    membership.CrewId,
                    membership.Crew?.CurrentSeasonStartDate,
                    cancellationToken);
            }
            catch
            {
                giftStats = new CrewmateGiftStatsDto();
            }

            isFinancialMember = await _mutualAidService.IsFinancialMemberAsync(
                userId.Value,
                membership.CrewId,
                membership,
                cancellationToken);

            var profileBreakdowns = await _mutualAidService.GetProfilePriorityBreakdownsAsync(
                userId.Value,
                membership.CrewId,
                cancellationToken);
            var givingSeasonBreakdown = profileBreakdowns.GivingSeason;
            var libraryBreakdown = profileBreakdowns.Library;
            priorityScore = libraryBreakdown.Score;

            var tierSummary = await _priorityTierService.GetSummaryForUserAsync(
                userId.Value,
                membership.CrewId,
                cancellationToken);

            var unsatisfiedThresholds = await _mutualAidRepository.GetUnsatisfiedThresholdsAsync(
                membership.CrewId,
                cancellationToken);
            var crew = membership.Crew
                ?? await _mutualAidRepository.GetCrewAsync(membership.CrewId, cancellationToken);
            isSurvivalRecipient = crew?.AllowSurvivalThresholds == true
                && unsatisfiedThresholds.Any(t => t.UserId == userId.Value);

            toggleThreshold = crew?.InNeedDefaultThreshold ?? 0m;
            canToggleOff = CrewInNeedService.CanToggleInNeedOff(
                giftStats.AverageMonthlyContributions,
                toggleThreshold);

            var nowInner = DateTime.UtcNow;
            var currentYearInner = nowInner.Year;
            var previousYearInner = currentYearInner - 1;
            var currentStartInner = new DateTime(currentYearInner, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var previousStartInner = new DateTime(previousYearInner, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var nextStartInner = new DateTime(currentYearInner + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var currentDonationsInner = await _donationRepository.SumCompletedUsdForUserInRangeAsync(
                userId.Value, currentStartInner, nextStartInner, cancellationToken);
            var previousDonationsInner = await _donationRepository.SumCompletedUsdForUserInRangeAsync(
                userId.Value, previousStartInner, currentStartInner, cancellationToken);

            return await WithMonsterWealthAsync(
                ProfileMapper.MapUser(
                    user,
                    giftStats,
                    membership,
                    isFinancialMember,
                    priorityScore,
                    membership.PercentBonus,
                    isSurvivalRecipient,
                    canToggleOff,
                    toggleThreshold,
                    previousDonationsInner,
                    currentDonationsInner,
                    previousYearInner,
                    currentYearInner,
                    ProfileMapper.ToDto(
                        givingSeasonBreakdown,
                        ProfileMapper.GivingSeasonStatusReason(membership, user)),
                    ProfileMapper.ToDto(
                        libraryBreakdown,
                        ProfileMapper.LibraryOfThingsStatusReason(membership)),
                    tierSummary.ViewerTier,
                    tierSummary.AverageScore),
                userId.Value,
                cancellationToken);
        }

        var now = DateTime.UtcNow;
        var currentYear = now.Year;
        var previousYear = currentYear - 1;
        var currentStart = new DateTime(currentYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var previousStart = new DateTime(previousYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextStart = new DateTime(currentYear + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var currentDonations = await _donationRepository.SumCompletedUsdForUserInRangeAsync(
            userId.Value, currentStart, nextStart, cancellationToken);
        var previousDonations = await _donationRepository.SumCompletedUsdForUserInRangeAsync(
            userId.Value, previousStart, currentStart, cancellationToken);

        return await WithMonsterWealthAsync(
            ProfileMapper.MapUser(
                user,
                giftStats,
                membership,
                isFinancialMember,
                priorityScore,
                membership?.PercentBonus ?? 0,
                isSurvivalRecipient,
                canToggleOff,
                toggleThreshold,
                previousDonations,
                currentDonations,
                previousYear,
                currentYear),
            userId.Value,
            cancellationToken);
    }

    private async Task<UserProfileDto> WithMonsterWealthAsync(
        UserProfileDto profile,
        int userId,
        CancellationToken cancellationToken)
    {
        var wealth = await _seaMonsters.WealthForUserAsync(userId, cancellationToken);
        profile.MonsterCount = wealth.MonsterCount;
        profile.VanquishedMonsterCount = wealth.VanquishedMonsterCount;
        profile.CaptiveWealth = wealth.CaptiveWealth;
        return profile;
    }
}
