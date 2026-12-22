using System.Security.Cryptography;
using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Application.Features.Fleets;
using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crews.Commands.CreateCrew;

public class CreateCrewCommandHandler : IRequestHandler<CreateCrewCommand, CrewOperationResponse>
{
    private readonly ICrewRepository _crewRepository;
    private readonly ICrewMembershipRepository _membershipRepository;
    private readonly IFleetRepository _fleetRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly ContentTenureService _contentTenureService;
    private readonly FleetMembershipService _fleetMembershipService;
    private readonly DefaultOrgContentSeeder _defaultOrgContentSeeder;
    private readonly UserPaymentPlatformPortabilityService _paymentPlatformPortability;
    private readonly LibraryMemberCleanupService _libraryMemberCleanupService;
    private readonly EmptyCrewCleanupService _emptyCrewCleanupService;
    private readonly IMutualAidService _mutualAidService;
    private readonly IUnitOfWork _unitOfWork;

    public CreateCrewCommandHandler(
        ICrewRepository crewRepository,
        ICrewMembershipRepository membershipRepository,
        IFleetRepository fleetRepository,
        ICurrentUserService currentUserService,
        ContentTenureService contentTenureService,
        FleetMembershipService fleetMembershipService,
        DefaultOrgContentSeeder defaultOrgContentSeeder,
        UserPaymentPlatformPortabilityService paymentPlatformPortability,
        LibraryMemberCleanupService libraryMemberCleanupService,
        EmptyCrewCleanupService emptyCrewCleanupService,
        IMutualAidService mutualAidService,
        IUnitOfWork unitOfWork)
    {
        _crewRepository = crewRepository;
        _membershipRepository = membershipRepository;
        _fleetRepository = fleetRepository;
        _currentUserService = currentUserService;
        _contentTenureService = contentTenureService;
        _fleetMembershipService = fleetMembershipService;
        _defaultOrgContentSeeder = defaultOrgContentSeeder;
        _paymentPlatformPortability = paymentPlatformPortability;
        _libraryMemberCleanupService = libraryMemberCleanupService;
        _emptyCrewCleanupService = emptyCrewCleanupService;
        _mutualAidService = mutualAidService;
        _unitOfWork = unitOfWork;
    }

    public async Task<CrewOperationResponse> Handle(CreateCrewCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId is null)
        {
            return new CrewOperationResponse { Success = false, Message = "Unauthorized" };
        }

        // Leaving the old crew and creating the new one must commit together, or a failure strands the user crewless.
        return await _unitOfWork.ExecuteInTransactionAsync(
            ct => CreateAsync(request, userId.Value, ct),
            cancellationToken);
    }

    private async Task<CrewOperationResponse> CreateAsync(
        CreateCrewCommand request,
        int userId,
        CancellationToken cancellationToken)
    {
        var existingMembership = await _membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (existingMembership is not null)
        {
            await LeaveCurrentCrewAsync(userId, existingMembership, cancellationToken);
        }

        var privacy = Enum.Parse<CrewPrivacy>(request.Privacy, ignoreCase: true);
        var scope = Enum.Parse<CrewScope>(request.Scope, ignoreCase: true);

        if (privacy == CrewPrivacy.FleetMembersOnly)
        {
            var noCrewFleet = await _fleetRepository.GetFleetMembershipForUserAsync(userId, cancellationToken);
            if (noCrewFleet is null)
            {
                return new CrewOperationResponse
                {
                    Success = false,
                    Message = "Fleet members only is available when you already belong to a fleet (for example after leaving a fleeted crew). Create the crew in that fleet first, or choose a different privacy setting."
                };
            }
        }

        var crew = new Crew
        {
            Name = request.Name.Trim(),
            MaxSize = request.MaxSize,
            Privacy = privacy,
            Scope = scope,
            CountryCode = scope == CrewScope.Local ? CountryCodes.Normalize(request.CountryCode) : null,
            JoinCode = await GenerateUniqueJoinCodeAsync(cancellationToken),
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow,
            AllowSurvivalThresholds = true,
            SurvivalThresholdContributionPercent = 50,
            RequireApprovalForEdits = true,
            InNeedDefaultThreshold = 20m,
            AllowCrewmateFileAttachments = ContentPermissionDefaults.AllowCrewmateFileAttachments,
            MinimumCrewmateTenureDaysForAttachments = ContentPermissionDefaults.MinimumCrewmateTenureDaysForAttachments,
            MinimumContributionForAttachments = ContentPermissionDefaults.MinimumContributionForAttachments
        };

        AllowedZipCodeSync.SetCrewZips(
            crew,
            scope == CrewScope.Local ? request.AllowedZipCodes : Array.Empty<string>());

        await _crewRepository.AddAsync(crew, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _membershipRepository.AddAsync(new CrewMembership
        {
            UserId = userId,
            CrewId = crew.Id,
            IsBanned = false,
            IsOrganizer = true,
            JoinedAt = DateTime.UtcNow
        }, cancellationToken);
        await _contentTenureService.OnJoinedCrewAsync(userId, crew.Id, cancellationToken);
        await _paymentPlatformPortability.RemountToCrewAsync(userId, crew.Id, cancellationToken);
        await _fleetMembershipService.AttachCreatedCrewToFleetIfNeededAsync(userId, crew.Id, cancellationToken);
        await _defaultOrgContentSeeder.SeedCrewDefaultsAsync(crew, userId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new CrewOperationResponse
        {
            Success = true,
            Message = "Crew created successfully",
            Crew = CrewMapper.MapCrew(crew, 1)
        };
    }

    private async Task LeaveCurrentCrewAsync(
        int userId,
        CrewMembership membership,
        CancellationToken cancellationToken)
    {
        var crewId = membership.CrewId;
        await _libraryMemberCleanupService.CleanupForDepartingMemberAsync(crewId, userId, cancellationToken);
        await _mutualAidService.RemoveMemberFromSeasonAsync(crewId, userId, cancellationToken);
        await _contentTenureService.OnLeftCrewAsync(userId, crewId, cancellationToken);
        await _paymentPlatformPortability.DetachFromCrewAsync(userId, cancellationToken);
        await _fleetMembershipService.RetainInFleetAsNoCrewAsync(userId, crewId, cancellationToken);
        _membershipRepository.MarkLeft(membership, DateTime.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _emptyCrewCleanupService.TryCleanupIfNoActiveMembersAsync(crewId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> GenerateUniqueJoinCodeAsync(CancellationToken cancellationToken)
    {
        const int maxAttempts = 10;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var code = GenerateJoinCode();
            if (await _crewRepository.GetByJoinCodeAsync(code, cancellationToken) is null)
            {
                return code;
            }
        }

        throw new InvalidOperationException("Unable to generate a unique join code.");
    }

    private static string GenerateJoinCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> result = stackalloc char[8];
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        for (var i = 0; i < 8; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }

        return new string(result);
    }
}
