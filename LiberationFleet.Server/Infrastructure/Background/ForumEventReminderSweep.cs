using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Forums;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Infrastructure.Background;

internal static class ForumEventReminderSweep
{
    private const int BatchSize = 50;

    /// <summary>Reminders found this long after the event started (e.g. after downtime) are dropped, not sent.</summary>
    private static readonly TimeSpan StaleAfterStart = TimeSpan.FromMinutes(30);

    public static async Task RunAsync(IServiceProvider sp, ILogger logger, CancellationToken cancellationToken)
    {
        var events = sp.GetRequiredService<IForumEventRepository>();
        var unitOfWork = sp.GetRequiredService<IUnitOfWork>();

        var utcNow = DateTime.UtcNow;
        var due = await events.GetDueRemindersAsync(utcNow, BatchSize, cancellationToken);
        if (due.Count == 0)
        {
            return;
        }

        var membershipRepository = sp.GetRequiredService<ICrewMembershipRepository>();
        var notifications = sp.GetRequiredService<NotificationService>();
        var sent = 0;

        foreach (var reminder in due)
        {
            reminder.SentAt = utcNow;
            var post = reminder.ForumPost;
            var startsAt = ForumEvents.AsUtc(post.EventStartsAt);
            if (post.IsDeleted || startsAt is null || utcNow > startsAt.Value + StaleAfterStart)
            {
                continue;
            }

            var isFleet = post.FleetId.HasValue;
            var crewId = post.CrewId
                ?? (await membershipRepository.GetActiveMembershipAsync(reminder.UserId, cancellationToken))?.CrewId;
            var space = isFleet ? "fleet" : "crew";

            try
            {
                await notifications.NotifyUserAsync(new CreateNotificationRequest
                {
                    UserId = reminder.UserId,
                    CrewId = crewId,
                    Kind = isFleet ? NotificationKind.FleetForumEventReminder : NotificationKind.ForumEventReminder,
                    Title = "Event reminder",
                    Body = $"An event in your {space} space {ForumEvents.DescribeLeadTime(startsAt.Value - utcNow)}.",
                    ActionUrl = $"/app/{space}/forums/{post.Id}?highlightId={post.Id}",
                    RelatedEntityId = post.Id
                }, cancellationToken);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Event reminder {ReminderId} failed to send.", reminder.Id);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (sent > 0)
        {
            logger.LogInformation("Sent {Count} event reminder(s).", sent);
        }
    }
}
