using FluentAssertions;
using LiberationFleet.Server.Domain;

namespace LiberationFleet.Server.Tests;

public class CrewProposalVotingEligibilityTests
{
    [Fact]
    public void IsEligible_RequiresPreferenceAndRecentActivity()
    {
        var now = DateTime.UtcNow;

        CrewProposalVotingEligibility.IsEligible(true, now.AddDays(-10), now).Should().BeTrue();
        CrewProposalVotingEligibility.IsEligible(false, now.AddDays(-10), now).Should().BeFalse();
        CrewProposalVotingEligibility.IsEligible(true, now.AddDays(-31), now).Should().BeFalse();
        CrewProposalVotingEligibility.IsEligible(true, null, now).Should().BeFalse();
    }
}
