using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.EmergencyRequests;
using LiberationFleet.Server.Application.Features.Gifts;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Infrastructure.Data;
using LiberationFleet.Server.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;
using Moq;

namespace LiberationFleet.Server.Tests.TestHelpers;

public static class HandlerTestFixture
{
    public static Mock<IUserRepository> CreateUserRepositoryMock()
    {
        return new Mock<IUserRepository>(MockBehavior.Strict);
    }

    public static Mock<ICrewRepository> CreateCrewRepositoryMock()
    {
        return new Mock<ICrewRepository>(MockBehavior.Strict);
    }

    public static Mock<ICrewMembershipRepository> CreateCrewMembershipRepositoryMock()
    {
        return new Mock<ICrewMembershipRepository>(MockBehavior.Strict);
    }

    public static Mock<IGiftRepository> CreateGiftRepositoryMock()
    {
        return new Mock<IGiftRepository>(MockBehavior.Strict);
    }

    public static Mock<IFriendshipRepository> CreateFriendshipRepositoryMock()
    {
        return new Mock<IFriendshipRepository>(MockBehavior.Loose);
    }

    public static Mock<IUserBlockRepository> CreateUserBlockRepositoryMock()
    {
        var mock = new Mock<IUserBlockRepository>(MockBehavior.Loose);
        mock.Setup(r => r.GetHiddenUserIdsForViewerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int>());
        return mock;
    }

    public static DefaultOrgContentSeeder CreateDefaultOrgContentSeeder()
    {
        var chatRepository = new Mock<IChatRepository>(MockBehavior.Loose);
        chatRepository
            .Setup(r => r.AddRoomAsync(It.IsAny<ChatRoom>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var ruleRepository = new Mock<IRuleRepository>(MockBehavior.Loose);
        ruleRepository
            .Setup(r => r.AddAsync(It.IsAny<CrewRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new DefaultOrgContentSeeder(
            chatRepository.Object,
            ruleRepository.Object,
            CreateFleetRepositoryMock().Object);
    }

    public static ContentTenureService CreateContentTenureService(
        Mock<IContentTenureRepository>? tenureRepository = null,
        Mock<ICrewMembershipRepository>? membershipRepository = null,
        Mock<IFleetRepository>? fleetRepository = null)
    {
        tenureRepository ??= new Mock<IContentTenureRepository>(MockBehavior.Loose);
        tenureRepository
            .Setup(r => r.GetCrewTenureAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserCrewContentTenure?)null);
        tenureRepository
            .Setup(r => r.GetFleetTenureAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserFleetContentTenure?)null);
        tenureRepository
            .Setup(r => r.AddCrewTenureAsync(It.IsAny<UserCrewContentTenure>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tenureRepository
            .Setup(r => r.AddFleetTenureAsync(It.IsAny<UserFleetContentTenure>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        membershipRepository ??= CreateCrewMembershipRepositoryMock();
        membershipRepository
            .Setup(r => r.GetActiveMembersByCrewIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<CrewMembership>());

        fleetRepository ??= CreateFleetRepositoryMock();

        return new ContentTenureService(
            tenureRepository.Object,
            membershipRepository.Object,
            fleetRepository.Object);
    }

    public static Mock<IFleetRepository> CreateFleetRepositoryMock()
    {
        var mock = new Mock<IFleetRepository>(MockBehavior.Strict);
        mock.Setup(r => r.GetFleetForCrewAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Fleet?)null);
        mock.Setup(r => r.GetFleetMembershipForUserAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FleetMembership?)null);
        return mock;
    }

    public static Mock<IPaymentPlatformRepository> CreatePaymentPlatformRepositoryMock(bool exists = true)
    {
        var mock = new Mock<IPaymentPlatformRepository>(MockBehavior.Strict);
        mock.Setup(r => r.ExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);
        mock.Setup(r => r.GetAllOrderedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PaymentPlatform>
            {
                new() { Id = 1, Name = "PayPal", SortOrder = 1 },
                new() { Id = 2, Name = "Cash App", SortOrder = 2 },
                new() { Id = 3, Name = "Venmo", SortOrder = 3 },
                new() { Id = 4, Name = "Zelle", SortOrder = 4 },
                new() { Id = 5, Name = "Cash/check", SortOrder = 0 }
            });
        return mock;
    }

    public static Mock<ICrewPaymentPlatformRepository> CreateCrewPaymentPlatformRepositoryMock(
        bool exists = true,
        int crewId = 1)
    {
        var mock = new Mock<ICrewPaymentPlatformRepository>(MockBehavior.Strict);
        mock.Setup(r => r.ExistsForCrewAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);
        mock.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => new CrewPaymentPlatform
            {
                Id = id,
                CrewId = crewId,
                Name = id switch
                {
                    1 => "PayPal",
                    2 => "Cash App",
                    3 => "Venmo",
                    _ => "Platform"
                }
            });
        mock.Setup(r => r.GetByCrewAndNameAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CrewPaymentPlatform?)null);
        mock.Setup(r => r.AddAsync(It.IsAny<CrewPaymentPlatform>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CrewPaymentPlatform platform, CancellationToken _) =>
            {
                platform.Id = 99;
                return platform;
            });
        return mock;
    }

    public static CrewPaymentPlatform CreateCrewPaymentPlatform(int id = 1, int crewId = 1, string name = "PayPal")
    {
        return new CrewPaymentPlatform
        {
            Id = id,
            CrewId = crewId,
            Name = name
        };
    }

    public static Mock<ICurrentUserService> CreateCurrentUserServiceMock(int? userId = 1)
    {
        var mock = new Mock<ICurrentUserService>(MockBehavior.Strict);
        mock.Setup(c => c.UserId).Returns(userId);
        return mock;
    }

    public static Mock<IMutualAidService> CreateMutualAidServiceMock()
    {
        var mock = new Mock<IMutualAidService>(MockBehavior.Loose);
        mock.Setup(m => m.ApplyGiftReceptionAsync(It.IsAny<Gift>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.OnCrewmatePriorityChangedAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.OnInNeedOfAidChangedAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.EnsureCurrentMonthSurvivalThresholdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.OnCrewContributionsChangedAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.TryEndSeasonIfCompleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.RecordIntermediaryFailureAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.RecordIntermediarySuccessAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.EnsureNextSeasonCyclesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.EnsurePrimarySeasonCycleExistsAsync(
                It.IsAny<int>(), It.IsAny<CrewMembership>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(m => m.GetPriorityScoreForUserAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<bool>(),
                It.IsAny<DateTime?>()))
            .ReturnsAsync(0m);
        mock.Setup(m => m.GetPriorityScoreBreakdownForUserAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<bool>(),
                It.IsAny<DateTime?>()))
            .ReturnsAsync(new PriorityScoreBreakdown(
                Score: 0m,
                CrewLifetimeContributions: 0m,
                EmergencyLevel: 0,
                MembershipBonus: 0m,
                UserLifetimeContributions: 0m,
                SurvivalThresholdAmount: 0m,
                BaseScore: 0m,
                PeopleRepresentedCount: 0,
                DisabilityLevel: 0,
                TargetedMinorityGroupCount: 0,
                PriorityMultiplier: 1,
                PercentBoost: 0,
                SacrificeBonusFactor: 1m,
                IsFinancialMember: false));
        mock.Setup(m => m.GetProfilePriorityBreakdownsAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((
                new PriorityScoreBreakdown(
                    Score: 0m,
                    CrewLifetimeContributions: 0m,
                    EmergencyLevel: 0,
                    MembershipBonus: 0m,
                    UserLifetimeContributions: 0m,
                    SurvivalThresholdAmount: 0m,
                    BaseScore: 0m,
                    PeopleRepresentedCount: 0,
                    DisabilityLevel: 0,
                    TargetedMinorityGroupCount: 0,
                    PriorityMultiplier: 1,
                    PercentBoost: 0,
                    SacrificeBonusFactor: 1m,
                    IsFinancialMember: false),
                new PriorityScoreBreakdown(
                    Score: 0m,
                    CrewLifetimeContributions: 0m,
                    EmergencyLevel: 0,
                    MembershipBonus: 0m,
                    UserLifetimeContributions: 0m,
                    SurvivalThresholdAmount: 0m,
                    BaseScore: 0m,
                    PeopleRepresentedCount: 0,
                    DisabilityLevel: 0,
                    TargetedMinorityGroupCount: 0,
                    PriorityMultiplier: 1,
                    PercentBoost: 0,
                    SacrificeBonusFactor: 1m,
                    IsFinancialMember: false)));
        mock.Setup(m => m.GetMonthlyContributionExcludingLotAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0m);
        mock.Setup(m => m.IsFinancialMemberAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CrewMembership>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(false);
        return mock;
    }

    public static Mock<IUnitOfWork> CreateUnitOfWorkMock()
    {
        var mock = new Mock<IUnitOfWork>(MockBehavior.Strict);
        mock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        mock.Setup(u => u.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<It.IsAnyType>>>(),
                It.IsAny<CancellationToken>()))
            .Returns(new InvocationFunc(invocation =>
                ((Delegate)invocation.Arguments[0]).DynamicInvoke(invocation.Arguments[1])!));
        return mock;
    }

    public static NotificationAvatarHydrator CreateNotificationAvatarHydrator(
        ApplicationDbContext? context = null)
    {
        if (context is not null)
        {
            var membershipRepository = new CrewMembershipRepository(context);
            var mutualAidRepository = new MutualAidRepository(context);
            var contentTenure = new ContentTenureService(
                new ContentTenureRepository(context),
                membershipRepository,
                new FleetRepository(context));
            return new NotificationAvatarHydrator(
                new UserRepository(context),
                new CrewRepository(context),
                membershipRepository,
                mutualAidRepository,
                contentTenure,
                new CrewAvatarVisibilityService(
                    membershipRepository,
                    mutualAidRepository,
                    contentTenure));
        }

        var userRepository = new Mock<IUserRepository>(MockBehavior.Loose);
        userRepository
            .Setup(r => r.GetAvatarResourceIdsAsync(It.IsAny<IReadOnlyList<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string?>());

        var membershipRepositoryMock = new Mock<ICrewMembershipRepository>(MockBehavior.Loose);
        membershipRepositoryMock
            .Setup(r => r.GetActiveMembersByCrewIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<CrewMembership>());

        var mutualAidRepositoryMock = new Mock<IMutualAidRepository>(MockBehavior.Loose);
        var tenureRepository = new Mock<IContentTenureRepository>(MockBehavior.Loose);
        tenureRepository
            .Setup(r => r.GetCrewTenuresForUsersAsync(
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<UserCrewContentTenure>());
        var contentTenureMocked = new ContentTenureService(
            tenureRepository.Object,
            membershipRepositoryMock.Object,
            new Mock<IFleetRepository>(MockBehavior.Loose).Object);

        return new NotificationAvatarHydrator(
            userRepository.Object,
            new Mock<ICrewRepository>(MockBehavior.Loose).Object,
            membershipRepositoryMock.Object,
            mutualAidRepositoryMock.Object,
            contentTenureMocked,
            new CrewAvatarVisibilityService(
                membershipRepositoryMock.Object,
                mutualAidRepositoryMock.Object,
                contentTenureMocked));
    }

    public static NotificationService CreateNotificationService(ApplicationDbContext context)
    {
        var realtimeNotifier = new Mock<INotificationRealtimeNotifier>(MockBehavior.Loose);
        realtimeNotifier
            .Setup(n => n.NotifyReceivedAsync(It.IsAny<int>(), It.IsAny<NotificationDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        realtimeNotifier
            .Setup(n => n.NotifyUnreadCountUpdatedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        realtimeNotifier
            .Setup(n => n.NotifyBadgeSummaryUpdatedAsync(
                It.IsAny<int>(),
                It.IsAny<NotificationBadgeSummaryResponse>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var blockRepository = new Mock<IUserBlockRepository>(MockBehavior.Loose);
        blockRepository
            .Setup(r => r.GetHiddenUserIdsForViewerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int>());

        var badgeSummaryService = new NotificationBadgeSummaryService(
            new NotificationRepository(context),
            blockRepository.Object);

        var pushSender = new Mock<IPushNotificationSender>(MockBehavior.Loose);
        pushSender
            .Setup(s => s.SendAsync(
                It.IsAny<int>(),
                It.IsAny<NotificationDto>(),
                It.IsAny<int?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new NotificationService(
            new NotificationRepository(context),
            realtimeNotifier.Object,
            pushSender.Object,
            badgeSummaryService,
            CreateNotificationAvatarHydrator(context),
            context);
    }

    public static NotificationService CreateNotificationService(
        Mock<INotificationRepository>? notificationRepository = null,
        Mock<INotificationRealtimeNotifier>? realtimeNotifier = null,
        Mock<IUnitOfWork>? unitOfWork = null)
    {
        if (notificationRepository is null)
        {
            notificationRepository = new Mock<INotificationRepository>(MockBehavior.Loose);
            notificationRepository
                .Setup(r => r.IsKindEnabledAsync(It.IsAny<int>(), It.IsAny<NotificationKind>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
        }

        notificationRepository
            .Setup(r => r.GetUnreadForUserAsync(
                It.IsAny<int>(),
                It.IsAny<IReadOnlySet<NotificationKind>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Notification>());
        notificationRepository
            .Setup(r => r.GetUserIdsWithKindDisabledAsync(
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<NotificationKind>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int>());
        notificationRepository
            .Setup(r => r.GetUserIdsWithContentMutedAsync(
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<MutedContentType>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int>());
        notificationRepository
            .Setup(r => r.GetPreferencesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<UserNotificationPreference>());
        notificationRepository
            .Setup(r => r.GetMutedContentsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<UserMutedContent>());
        notificationRepository
            .Setup(r => r.GetHiddenContentsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<UserHiddenContent>());

        realtimeNotifier ??= new Mock<INotificationRealtimeNotifier>(MockBehavior.Loose);
        realtimeNotifier
            .Setup(n => n.NotifyBadgeSummaryUpdatedAsync(
                It.IsAny<int>(),
                It.IsAny<NotificationBadgeSummaryResponse>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        unitOfWork ??= CreateUnitOfWorkMock();

        var blockRepository = new Mock<IUserBlockRepository>(MockBehavior.Loose);
        blockRepository
            .Setup(r => r.GetHiddenUserIdsForViewerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int>());

        var badgeSummaryService = new NotificationBadgeSummaryService(
            notificationRepository.Object,
            blockRepository.Object);

        var pushSender = new Mock<IPushNotificationSender>(MockBehavior.Loose);
        pushSender
            .Setup(s => s.SendAsync(
                It.IsAny<int>(),
                It.IsAny<NotificationDto>(),
                It.IsAny<int?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new NotificationService(
            notificationRepository.Object,
            realtimeNotifier.Object,
            pushSender.Object,
            badgeSummaryService,
            CreateNotificationAvatarHydrator(),
            unitOfWork.Object);
    }

    public static MutualAidService CreateMutualAidService(ApplicationDbContext context)
    {
        var membershipRepository = new CrewMembershipRepository(context);
        var paymentPlatformPortability = new UserPaymentPlatformPortabilityService(
            new UserRepository(context),
            new CrewPaymentPlatformRepository(context),
            context);
        return new MutualAidService(
            new MutualAidRepository(context),
            membershipRepository,
            new GiftRepository(context),
            new EmergencyRequestRepository(context),
            new EmergencyReconciliationService(new MutualAidRepository(context)),
            CreateNotificationService(context),
            paymentPlatformPortability,
            context);
    }

    public static CustomGiftRecordingService CreateCustomGiftRecordingService(
        ApplicationDbContext context,
        MutualAidService? mutualAidService = null)
    {
        mutualAidService ??= CreateMutualAidService(context);
        var mutualAidRepository = new MutualAidRepository(context);
        var emergencyRequestRepository = new EmergencyRequestRepository(context);
        return new CustomGiftRecordingService(
            new GiftRepository(context),
            mutualAidRepository,
            emergencyRequestRepository,
            new EmergencyReconciliationService(mutualAidRepository),
            mutualAidService,
            context);
    }

    public static Mock<IPasswordHasher> CreatePasswordHasherMock(
        string hashedPassword = "hashed-password",
        bool verifyResult = true)
    {
        var mock = new Mock<IPasswordHasher>(MockBehavior.Strict);
        mock.Setup(h => h.Hash(It.IsAny<string>())).Returns(hashedPassword);
        mock.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(verifyResult);
        return mock;
    }

    public static Mock<ITokenService> CreateTokenServiceMock(string token = "jwt-token")
    {
        var mock = new Mock<ITokenService>(MockBehavior.Strict);
        mock.Setup(t => t.GenerateJwtToken(It.IsAny<User>())).Returns(token);
        return mock;
    }

    public static Mock<IPasswordResetTokenRepository> CreatePasswordResetTokenRepositoryMock()
    {
        return new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
    }

    public static ILogger<T> CreateNullLogger<T>() => Microsoft.Extensions.Logging.Abstractions.NullLogger<T>.Instance;

    public static User CreateUser(
        int id = 1,
        string username = "testuser",
        string email = "test@example.com",
        string passwordHash = "hashed-password",
        string? zipCode = null,
        string? countryCode = null)
    {
        _ = zipCode;
        _ = countryCode;
        return new User
        {
            Id = id,
            Username = username,
            Email = email,
            PasswordHash = passwordHash,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
    }

    public static PasswordResetToken CreateResetToken(
        User user,
        string token = "reset-token",
        bool isUsed = false,
        DateTime? expiresAt = null)
    {
        return new PasswordResetToken
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt ?? DateTime.UtcNow.AddHours(1),
            IsUsed = isUsed
        };
    }

    public static Crew CreateCrew(
        int id = 1,
        string name = "Test Crew",
        int maxSize = 10,
        CrewPrivacy privacy = CrewPrivacy.Public,
        CrewScope scope = CrewScope.Online,
        string? zipCode = null,
        int? radiusMiles = null,
        string joinCode = "ABC12345",
        int createdByUserId = 1,
        IEnumerable<string>? allowedZipCodes = null,
        string? countryCode = null)
    {
        var crew = new Crew
        {
            Id = id,
            Name = name,
            MaxSize = maxSize,
            Privacy = privacy,
            Scope = scope,
            CountryCode = countryCode,
            JoinCode = joinCode,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow
        };

        var zips = allowedZipCodes?.ToList()
            ?? (zipCode is not null ? [zipCode] : Array.Empty<string>().ToList());
        if (zips.Count > 0 && crew.CountryCode is null)
        {
            crew.CountryCode = "US";
        }

        foreach (var zip in zips)
        {
            crew.AllowedZipCodes.Add(new CrewAllowedZipCode { ZipCode = zip, CrewId = id });
        }

        return crew;
    }

    public static CrewMembership CreateMembership(User user, Crew crew, bool isBanned = false)
    {
        return new CrewMembership
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            CrewId = crew.Id,
            Crew = crew,
            IsBanned = isBanned,
            JoinedAt = DateTime.UtcNow
        };
    }
}
