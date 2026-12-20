using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Features.Forums;
using LiberationFleet.Server.Application.Features.Forums.Commands.CreateForumPost;
using LiberationFleet.Server.Application.Features.Forums.Commands.UpdateForumPost;
using LiberationFleet.Server.Application.Features.Forums.Events;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumPostDetail;
using LiberationFleet.Server.Application.Features.Mentions;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Infrastructure.Background;
using LiberationFleet.Server.Infrastructure.Data;
using LiberationFleet.Server.Infrastructure.Persistence.Repositories;
using LiberationFleet.Server.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;

namespace LiberationFleet.Server.Tests.Application.Features.Forums;

public class ForumEventTests
{
    [Fact]
    public void ValidateStart_AllowsUnchangedPastStart_RejectsNewPastOrFarFuture()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var past = now.AddHours(-1);

        ForumEvents.ValidateStart(null, past, now).Should().BeNull();
        ForumEvents.ValidateStart(past, past, now).Should().BeNull();
        ForumEvents.ValidateStart(past, null, now).Should().Be("Event time must be in the future.");
        ForumEvents.ValidateStart(now.AddYears(3), null, now).Should().Be("Event time must be within the next two years.");
        ForumEvents.ValidateStart(now.AddDays(3), null, now).Should().BeNull();
    }

    [Fact]
    public void DescribeLeadTime_ReadsNaturally()
    {
        ForumEvents.DescribeLeadTime(TimeSpan.FromMinutes(90)).Should().Be("starts in 1 hour 30 minutes");
        ForumEvents.DescribeLeadTime(TimeSpan.FromMinutes(1)).Should().Be("starts in 1 minute");
        ForumEvents.DescribeLeadTime(TimeSpan.FromHours(50)).Should().Be("starts in 2 days 2 hours");
        ForumEvents.DescribeLeadTime(TimeSpan.Zero).Should().Be("is starting now");
    }

    [Fact]
    public async Task CreateEvent_ShowsInUpcomingSoonestFirst_PastEventsStayOutOfUpcomingButInFeed()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var (ada, _) = await SeedCrewAsync(context);
        var now = DateTime.UtcNow;

        (await CreatePost(context, ada.Id, now.AddDays(5))).Success.Should().BeTrue();
        (await CreatePost(context, ada.Id, now.AddDays(1))).Success.Should().BeTrue();
        (await CreatePost(context, ada.Id, null)).Success.Should().BeTrue();
        var past = await CreatePost(context, ada.Id, now.AddHours(-2));
        past.Success.Should().BeFalse();
        past.Message.Should().Be("Event time must be in the future.");

        var later = await context.ForumPosts.OrderByDescending(p => p.EventStartsAt).FirstAsync();
        context.ForumPosts.Add(new ForumPost
        {
            CrewId = later.CrewId,
            AuthorUserId = ada.Id,
            EventStartsAt = now.AddDays(-1)
        });
        await context.SaveChangesAsync();

        var upcoming = await Upcoming(context, ada.Id).Handle(new GetUpcomingForumEventsQuery(Fleet: false), CancellationToken.None);

        upcoming.Success.Should().BeTrue();
        upcoming.Items.Should().HaveCount(2);
        upcoming.Items[0].EventStartsAt.Should().BeBefore(upcoming.Items[1].EventStartsAt!.Value);
        context.ForumPosts.Count().Should().Be(4);
    }

    [Fact]
    public async Task Attendance_TogglesAndListsAttendees_OnlyForCrewmates()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var (ada, crew) = await SeedCrewAsync(context);
        var bo = await AddUserAsync(context, "bo");
        await AddMemberAsync(context, bo, crew);
        var outsider = await AddUserAsync(context, "zed");
        var postId = (await CreatePost(context, ada.Id, DateTime.UtcNow.AddDays(2))).PostId!.Value;

        var adaGoing = await Attend(context, ada.Id).Handle(new SetForumEventAttendanceCommand(postId, true), CancellationToken.None);
        var boGoing = await Attend(context, bo.Id).Handle(new SetForumEventAttendanceCommand(postId, true), CancellationToken.None);
        var again = await Attend(context, bo.Id).Handle(new SetForumEventAttendanceCommand(postId, true), CancellationToken.None);
        adaGoing.AttendeeCount.Should().Be(1);
        boGoing.AttendeeCount.Should().Be(2);
        again.AttendeeCount.Should().Be(2);

        var stranger = await Attend(context, outsider.Id).Handle(new SetForumEventAttendanceCommand(postId, true), CancellationToken.None);
        stranger.Success.Should().BeFalse();

        var attendees = await Attendees(context, ada.Id).Handle(new GetForumEventAttendeesQuery(postId), CancellationToken.None);
        attendees.Items.Select(a => a.UserId).Should().Equal(ada.Id, bo.Id);

        var boLeaves = await Attend(context, bo.Id).Handle(new SetForumEventAttendanceCommand(postId, false), CancellationToken.None);
        boLeaves.Attending.Should().BeFalse();
        boLeaves.AttendeeCount.Should().Be(1);

        var detail = await Detail(context, ada.Id).Handle(new GetForumPostDetailQuery(postId), CancellationToken.None);
        detail.Post!.AttendeeCount.Should().Be(1);
        detail.Post.IsAttending.Should().BeTrue();
    }

    [Fact]
    public async Task Reminder_RejectsPastTime_RetimesOnReschedule_AndClearingEventDropsEventData()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var (ada, _) = await SeedCrewAsync(context);
        var start = DateTime.UtcNow.AddHours(3);
        var postId = (await CreatePost(context, ada.Id, start)).PostId!.Value;

        var tooEarly = await Remind(context, ada.Id).Handle(new SetForumEventReminderCommand(postId, 4 * 60), CancellationToken.None);
        tooEarly.Success.Should().BeFalse();
        tooEarly.Message.Should().Be("That reminder time has already passed.");

        var set = await Remind(context, ada.Id).Handle(new SetForumEventReminderCommand(postId, 90), CancellationToken.None);
        set.Success.Should().BeTrue();
        var detail = await Detail(context, ada.Id).Handle(new GetForumPostDetailQuery(postId), CancellationToken.None);
        detail.Post!.MyReminderMinutesBefore.Should().Be(90);

        var moved = start.AddDays(1);
        (await UpdatePost(context, ada.Id, postId, moved)).Success.Should().BeTrue();
        var reminder = await context.ForumEventReminders.AsNoTracking().SingleAsync();
        reminder.RemindAt.Should().BeCloseTo(moved.AddMinutes(-90), TimeSpan.FromSeconds(1));

        await Attend(context, ada.Id).Handle(new SetForumEventAttendanceCommand(postId, true), CancellationToken.None);
        (await UpdatePost(context, ada.Id, postId, null)).Success.Should().BeTrue();
        (await context.ForumEventReminders.CountAsync()).Should().Be(0);
        (await context.ForumEventAttendees.CountAsync()).Should().Be(0);
        (await context.ForumPosts.AsNoTracking().SingleAsync()).EventStartsAt.Should().BeNull();
    }

    [Fact]
    public async Task Sweep_SendsDueRemindersOnce_AndSkipsStaleOrDeletedEvents()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var (ada, crew) = await SeedCrewAsync(context);
        var now = DateTime.UtcNow;
        var soon = new ForumPost { CrewId = crew.Id, AuthorUserId = ada.Id, EventStartsAt = now.AddMinutes(30) };
        var stale = new ForumPost { CrewId = crew.Id, AuthorUserId = ada.Id, EventStartsAt = now.AddHours(-3) };
        var deleted = new ForumPost { CrewId = crew.Id, AuthorUserId = ada.Id, EventStartsAt = now.AddMinutes(30), IsDeleted = true };
        context.ForumPosts.AddRange(soon, stale, deleted);
        await context.SaveChangesAsync();
        context.ForumEventReminders.AddRange(
            Reminder(soon, ada, 45, now.AddMinutes(-15)),
            Reminder(stale, ada, 60, now.AddHours(-4)),
            Reminder(deleted, ada, 45, now.AddMinutes(-15)));
        await context.SaveChangesAsync();

        var services = new ServiceCollection()
            .AddSingleton<IForumEventRepository>(new ForumEventRepository(context))
            .AddSingleton<ICrewMembershipRepository>(new CrewMembershipRepository(context))
            .AddSingleton<IUnitOfWork>(context)
            .AddSingleton(HandlerTestFixture.CreateNotificationService(context))
            .BuildServiceProvider();

        await ForumEventReminderSweep.RunAsync(services, NullLogger.Instance, CancellationToken.None);
        await ForumEventReminderSweep.RunAsync(services, NullLogger.Instance, CancellationToken.None);

        var notes = await context.Notifications.AsNoTracking().ToListAsync();
        notes.Should().ContainSingle();
        notes[0].Kind.Should().Be(NotificationKind.ForumEventReminder);
        notes[0].Body.Should().StartWith("An event in your crew space starts in ");
        notes[0].ActionUrl.Should().Be($"/app/crew/forums/{soon.Id}?highlightId={soon.Id}");
        (await context.ForumEventReminders.CountAsync(r => r.SentAt == null)).Should().Be(0);
    }

    private static ForumEventReminder Reminder(ForumPost post, User user, int minutes, DateTime remindAt) => new()
    {
        ForumPostId = post.Id,
        UserId = user.Id,
        MinutesBefore = minutes,
        RemindAt = remindAt
    };

    private static Task<LiberationFleet.Server.Application.Features.Forums.Contracts.ForumOperationResponse> CreatePost(
        ApplicationDbContext context,
        int userId,
        DateTime? startsAt) =>
        new CreateForumPostCommandHandler(
            User(userId),
            new CrewMembershipRepository(context),
            new ForumRepository(context),
            new CryptoRepository(context),
            Mentions(context),
            context).Handle(new CreateForumPostCommand("nonce", "cipher", 1, false, [], null, startsAt), CancellationToken.None);

    private static Task<LiberationFleet.Server.Application.Features.Forums.Contracts.ForumOperationResponse> UpdatePost(
        ApplicationDbContext context,
        int userId,
        int postId,
        DateTime? startsAt) =>
        new UpdateForumPostCommandHandler(
            User(userId),
            new CrewMembershipRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            new CryptoRepository(context),
            Mentions(context),
            context).Handle(new UpdateForumPostCommand(postId, "nonce2", "cipher2", 1, [], startsAt), CancellationToken.None);

    private static ContentMentionService Mentions(ApplicationDbContext context) =>
        new(
            new CrewMembershipRepository(context),
            new FleetRepository(context),
            new ContentMentionRepository(context),
            new UserRepository(context),
            new UserBlockRepository(context),
            HandlerTestFixture.CreateNotificationService(context),
            context);

    private static GetUpcomingForumEventsQueryHandler Upcoming(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            new FleetRepository(context),
            new UserRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            new CryptoRepository(context),
            new UserBlockRepository(context),
            Avatars(context));

    private static SetForumEventAttendanceCommandHandler Attend(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            new FleetRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            context);

    private static GetForumEventAttendeesQueryHandler Attendees(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            new FleetRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            Avatars(context));

    private static SetForumEventReminderCommandHandler Remind(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            new FleetRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            context);

    private static GetForumPostDetailQueryHandler Detail(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            new UserRepository(context),
            new ForumRepository(context),
            new ForumEventRepository(context),
            new CryptoRepository(context),
            new UserBlockRepository(context),
            Avatars(context));

    private static CrewAvatarVisibilityService Avatars(ApplicationDbContext context)
    {
        var membership = new CrewMembershipRepository(context);
        return new CrewAvatarVisibilityService(
            membership,
            new MutualAidRepository(context),
            new ContentTenureService(new ContentTenureRepository(context), membership, new FleetRepository(context)));
    }

    private static ICurrentUserService User(int userId) =>
        HandlerTestFixture.CreateCurrentUserServiceMock(userId).Object;

    private static async Task<(User User, Crew Crew)> SeedCrewAsync(ApplicationDbContext context)
    {
        var ada = await AddUserAsync(context, "ada");
        var crew = new Crew
        {
            Name = "Harbor",
            MaxSize = 8,
            Privacy = CrewPrivacy.Public,
            Scope = CrewScope.Online,
            JoinCode = "HARBOR1",
            CreatedByUserId = ada.Id,
            CreatedAt = DateTime.UtcNow
        };
        context.Crews.Add(crew);
        await context.SaveChangesAsync();
        await AddMemberAsync(context, ada, crew);
        return (ada, crew);
    }

    private static async Task<User> AddUserAsync(ApplicationDbContext context, string name)
    {
        var user = new User
        {
            Username = name,
            Email = $"{name}@example.com",
            PasswordHash = "hash",
            CreatedAt = DateTime.UtcNow
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task AddMemberAsync(ApplicationDbContext context, User user, Crew crew)
    {
        context.CrewMemberships.Add(new CrewMembership { UserId = user.Id, CrewId = crew.Id, JoinedAt = DateTime.UtcNow });
        await context.SaveChangesAsync();
    }
}
