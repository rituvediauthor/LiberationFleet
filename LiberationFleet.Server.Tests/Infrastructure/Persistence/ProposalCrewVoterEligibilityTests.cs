using FluentAssertions;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Infrastructure.Persistence.Repositories;
using LiberationFleet.Server.Tests.TestHelpers;

namespace LiberationFleet.Server.Tests.Infrastructure.Persistence;

public class ProposalCrewVoterEligibilityTests
{
    [Fact]
    public async Task GetActiveCrewMemberCount_ExcludesInactiveAndOptedOut()
    {
        await using var context = TestDbContextFactory.Create();
        await TestDbContextFactory.SeedPaymentPlatformsAsync(context);

        var crew = new Crew
        {
            Name = "Eligibility Crew",
            JoinCode = "ELIG01",
            CreatedAt = DateTime.UtcNow
        };
        context.Crews.Add(crew);
        await context.SaveChangesAsync();

        var activeVoter = await AddMemberAsync(context, crew.Id, "active-voter", votes: true, daysAgo: 2);
        await AddMemberAsync(context, crew.Id, "inactive-voter", votes: true, daysAgo: 45);
        await AddMemberAsync(context, crew.Id, "active-optout", votes: false, daysAgo: 1);
        _ = activeVoter;

        var repo = new ProposalRepository(context);
        var count = await repo.GetActiveCrewMemberCountAsync(crew.Id);

        count.Should().Be(1);
    }

    [Fact]
    public async Task UserVotesInCrewProposalsAsync_RespectsActivityWindow()
    {
        await using var context = await TestDbContextFactory.CreateWithUserAsync();
        var user = context.Users.Single();
        user.VotesInCrewProposals = true;
        user.LastLoginAt = DateTime.UtcNow.AddDays(-40);
        await context.SaveChangesAsync();

        var repo = new ProposalRepository(context);
        (await repo.UserVotesInCrewProposalsAsync(user.Id)).Should().BeFalse();

        user.LastLoginAt = DateTime.UtcNow.AddDays(-5);
        await context.SaveChangesAsync();
        (await repo.UserVotesInCrewProposalsAsync(user.Id)).Should().BeTrue();
    }

    private static async Task<User> AddMemberAsync(
        LiberationFleet.Server.Infrastructure.Data.ApplicationDbContext context,
        int crewId,
        string username,
        bool votes,
        int daysAgo)
    {
        var user = new User
        {
            Username = username,
            Email = $"{username}@example.com",
            PasswordHash = "x",
            IsActive = true,
            VotesInCrewProposals = votes,
            LastLoginAt = DateTime.UtcNow.AddDays(-daysAgo)
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        context.CrewMemberships.Add(new CrewMembership
        {
            CrewId = crewId,
            UserId = user.Id,
            JoinedAt = DateTime.UtcNow.AddDays(-60),
            IsBanned = false,
            IsPlaceholderMember = false
        });
        await context.SaveChangesAsync();
        return user;
    }
}
