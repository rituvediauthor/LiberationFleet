using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Tests.Application.Features.Library;

public class LibraryAdultContentRulesTests
{
    private const int CrewId = 5;
    private const int CreatorId = 10;
    private const int ViewerId = 20;

    [Theory]
    [InlineData(AdultContentPreference.Block, false)]
    [InlineData(AdultContentPreference.Ask, true)]
    [InlineData(AdultContentPreference.Show, true)]
    public void AdultOffering_VisibilityFollowsViewerPreference(AdultContentPreference preference, bool expected)
    {
        var offering = Offering(isAdult: true);

        LibraryOfferingRules.CanViewerAccessOffering(offering, ViewerId, 1, null, null, preference, viewerCrewId: CrewId)
            .Should().Be(expected);
    }

    [Fact]
    public void NonAdultOffering_IsVisibleUnderBlock()
    {
        LibraryOfferingRules.CanViewerAccessOffering(
                Offering(isAdult: false), ViewerId, 1, null, null, AdultContentPreference.Block, viewerCrewId: CrewId)
            .Should().BeTrue();
    }

    [Fact]
    public void CreatorAndHolder_AlwaysSeeTheirAdultOffering()
    {
        var offering = Offering(isAdult: true);

        LibraryOfferingRules.IsHiddenAsAdult(offering, CreatorId, null, AdultContentPreference.Block).Should().BeFalse();
        LibraryOfferingRules.IsHiddenAsAdult(offering, ViewerId, ViewerId, AdultContentPreference.Block).Should().BeFalse();
        LibraryOfferingRules.IsHiddenAsAdult(offering, ViewerId, CreatorId, AdultContentPreference.Block).Should().BeTrue();
    }

    private static LibraryOffering Offering(bool isAdult) => new()
    {
        CrewId = CrewId,
        CreatorUserId = CreatorId,
        Kind = LibraryOfferingKind.Service,
        MinimumViewerTier = 1,
        IsAdultContent = isAdult
    };
}
