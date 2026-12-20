using System.Text.Json;
using System.Text.Json.Nodes;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Features.Gifts.Queries.GetNextAid;
using LiberationFleet.Server.Application.Features.SeaMonsters;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Infrastructure.Data;
using LiberationFleet.Server.Infrastructure.Persistence.Repositories;
using LiberationFleet.Server.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Features.SeaMonsters;

public class SeaMonsterTests
{
    [Fact]
    public async Task List_OrdersActiveByRemainingThenPriority_ThenVanquishedNewestThenId()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var user = await AddUserAsync(context, "ada");
        var sameTime = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        context.SeaMonsters.AddRange(
            Monster(user, "Tide", 20, 10, 2),
            Monster(user, "Shoal", 20, 10, 1),
            Monster(user, "Reef", 20, 5, 9),
            Monster(user, "Old", 8, 0, 3, vanquishedAt: sameTime),
            Monster(user, "AlsoOld", 8, 0, 4, vanquishedAt: sameTime),
            Monster(user, "Fresh", 8, 0, 5, vanquishedAt: sameTime.AddDays(1)));
        await context.SaveChangesAsync();

        var result = await List(context, user.Id)
            .Handle(new ListSeaMonstersQuery(), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Items.Select(item => item.Name).Should().Equal("Reef", "Shoal", "Tide", "Fresh", "Old", "AlsoOld");
        result.Items.Where(item => item.IsVanquished).Should().OnlyContain(item => item.MinimumMonthlyPayment == null);
    }

    [Fact]
    public async Task Create_RejectsDuplicatePriority_NegativeMinimum_AndExtraDecimals_AutoAssignsPriority()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var user = await AddUserAsync(context, "bea");
        var handler = Create(context, user.Id);

        var created = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null, "kraken"),
            AmountNeeded = 40.5m,
            Priority = 1,
            MinimumMonthlyPayment = 0,
            MonthlyLootAmount = 5,
            IsEmergency = true
        }), CancellationToken.None);

        created.Success.Should().BeTrue();
        created.Monster!.HasEncryptedContent.Should().BeTrue();
        created.Monster.Name.Should().BeEmpty();
        created.Monster.Description.Should().BeNull();
        created.Monster.OwnerEncryptedContent!.Ciphertext.Should().Be("owner-kraken");
        created.Monster.EncryptedContent.Should().BeNull();
        created.Monster.AmountRemaining.Should().Be(40.5m);
        created.Monster.MinimumMonthlyPayment.Should().BeNull();
        created.Monster.MonthlyLootAmount.Should().Be(5m);
        created.Monster.IsEmergency.Should().BeTrue();

        var duplicate = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null),
            AmountNeeded = 10,
            Priority = 1
        }), CancellationToken.None);
        duplicate.Success.Should().BeFalse();

        var auto = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null),
            AmountNeeded = 12
        }), CancellationToken.None);
        auto.Success.Should().BeTrue();
        auto.Monster!.Priority.Should().Be(2);

        var negative = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null),
            AmountNeeded = 10,
            Priority = 3,
            MinimumMonthlyPayment = -1
        }), CancellationToken.None);
        negative.Success.Should().BeFalse();

        var decimals = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null),
            AmountNeeded = 10.001m,
            Priority = 3
        }), CancellationToken.None);
        decimals.Success.Should().BeFalse();

        var plaintext = await handler.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            AmountNeeded = 10
        }), CancellationToken.None);
        plaintext.Success.Should().BeFalse();
        plaintext.Message.Should().Be("Encrypted name and description are required.");
    }

    [Fact]
    public async Task Encryption_CrewCopyRequiredForCrewKey_StoresOnlyCiphertext_AndScopesPayloadsToViewer()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var ada = await AddUserAsync(context, "enc-ada");
        var bea = await AddUserAsync(context, "enc-bea");
        var crew = await AddCrewAsync(context, ada, "Enc Crew", "ENCCREW1");
        await AddMemberAsync(context, bea, crew);

        var missingCrewCopy = await Create(context, ada.Id).Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null),
            AmountNeeded = 10
        }), CancellationToken.None);
        missingCrewCopy.Success.Should().BeFalse();

        var wrongCrew = await Create(context, ada.Id).Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(crew.Id + 99),
            AmountNeeded = 10
        }), CancellationToken.None);
        wrongCrew.Success.Should().BeFalse();

        var created = await Create(context, ada.Id).Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(crew.Id, "secret"),
            AmountNeeded = 10
        }), CancellationToken.None);
        created.Success.Should().BeTrue();

        var row = await context.SeaMonsters.AsNoTracking().SingleAsync(m => m.Id == created.Monster!.Id);
        row.Name.Should().BeEmpty();
        row.Description.Should().BeNull();
        row.HasEncryptedContent.Should().BeTrue();
        var envelopes = await context.EncryptedContentEnvelopes.AsNoTracking()
            .Where(e => e.ResourceId == row.Id.ToString())
            .ToListAsync();
        envelopes.Should().ContainSingle(e => e.ContentType == EncryptedContentType.SeaMonster && e.CrewId == crew.Id);
        envelopes.Should().ContainSingle(e => e.ContentType == EncryptedContentType.SeaMonsterOwnerCopy && e.CrewId == null);

        var asCrewmate = (await ListCrew(context, bea.Id).Handle(new ListCrewSeaMonstersQuery(), CancellationToken.None))
            .Items.Single();
        asCrewmate.EncryptedContent!.Ciphertext.Should().Be("crew-secret");
        asCrewmate.OwnerEncryptedContent.Should().BeNull();
        asCrewmate.CrewCopyCrewId.Should().BeNull();

        var asOwner = (await List(context, ada.Id).Handle(new ListSeaMonstersQuery(), CancellationToken.None));
        asOwner.CrewId.Should().Be(crew.Id);
        asOwner.Items.Single().OwnerEncryptedContent!.Ciphertext.Should().Be("owner-secret");
        asOwner.Items.Single().CrewCopyCrewId.Should().Be(crew.Id);
    }

    [Fact]
    public async Task Update_IsPartial_ClearsMinimumOnZeroOrNull_AndRefusesVanquished()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var user = await AddUserAsync(context, "cy");
        var create = Create(context, user.Id);
        var created = await create.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(null, "serpent"),
            AmountNeeded = 30,
            Priority = 4,
            MinimumMonthlyPayment = 12,
            MonthlyLootAmount = 8
        }), CancellationToken.None);
        var id = created.Monster!.Id;
        var update = Update(context, user.Id);

        var plaintextRename = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["name"] = "Serpent II" }),
            CancellationToken.None);
        plaintextRename.Success.Should().BeFalse();

        var renamed = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["encrypted"] = EncNode(null, "serpent-2") }),
            CancellationToken.None);
        renamed.Success.Should().BeTrue();
        renamed.Monster!.OwnerEncryptedContent!.Ciphertext.Should().Be("owner-serpent-2");
        renamed.Monster.MinimumMonthlyPayment.Should().Be(12);
        renamed.Monster.MonthlyLootAmount.Should().Be(8);
        renamed.Monster.Priority.Should().Be(4);

        var cleared = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["minimumMonthlyPayment"] = 0 }),
            CancellationToken.None);
        cleared.Monster!.MinimumMonthlyPayment.Should().BeNull();

        await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["minimumMonthlyPayment"] = 3.25m }),
            CancellationToken.None);
        var nulled = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["minimumMonthlyPayment"] = JsonNode.Parse("null") }),
            CancellationToken.None);
        nulled.Monster!.MinimumMonthlyPayment.Should().BeNull();

        var lootCleared = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["monthlyLootAmount"] = 0, ["isEmergency"] = true }),
            CancellationToken.None);
        lootCleared.Monster!.MonthlyLootAmount.Should().BeNull();
        lootCleared.Monster.IsEmergency.Should().BeTrue();

        var vanquished = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["amountRemaining"] = 0 }),
            CancellationToken.None);
        vanquished.Monster!.IsVanquished.Should().BeTrue();
        vanquished.Monster.VanquishedAt.Should().NotBeNull();

        var refused = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["priority"] = 7 }),
            CancellationToken.None);
        refused.Success.Should().BeFalse();
        refused.Message.Should().Be("A vanquished monster cannot be edited.");

        var rekeyed = await update.Handle(
            new UpdateSeaMonsterCommand(id, new JsonObject { ["encrypted"] = EncNode(null, "rekey") }),
            CancellationToken.None);
        rekeyed.Success.Should().BeTrue();
        rekeyed.Monster!.OwnerEncryptedContent!.Ciphertext.Should().Be("owner-rekey");
    }

    [Fact]
    public async Task Attack_OtherCreatesContributionGiftWithoutCapacity_SelfDoesNotContribute()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var giver = await AddUserAsync(context, "giver");
        var recipient = await AddUserAsync(context, "recipient");
        var stranger = await AddUserAsync(context, "stranger");
        var crew = await AddCrewAsync(context, giver, "Attack Crew", "ATTACK1");
        await AddMemberAsync(context, recipient, crew);
        var platform = new CrewPaymentPlatform { CrewId = crew.Id, Name = "Venmo" };
        context.CrewPaymentPlatforms.Add(platform);
        await context.SaveChangesAsync();

        var monster = await Create(context, recipient.Id).Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(crew.Id, "kraken"),
            AmountNeeded = 25,
            Priority = 1,
            MonthlyLootAmount = 8
        }), CancellationToken.None);

        var attack = Attack(context, giver.Id);
        var first = await attack.Handle(
            new AttackSeaMonsterCommand(monster.Monster!.Id, 10, platform.Id),
            CancellationToken.None);
        first.Success.Should().BeTrue();
        first.Monster!.AmountRemaining.Should().Be(15);
        first.Attack!.Name.Should().BeEmpty();
        first.Attack.EncryptedContent!.Ciphertext.Should().Be("crew-kraken");
        first.GiftId.Should().NotBeNull();
        (await context.SeaMonsterAttacks.AsNoTracking().SingleAsync(a => a.GiftId == first.GiftId))
            .Name.Should().BeEmpty();

        var gift = await context.Gifts.FindAsync(first.GiftId!.Value);
        gift.Should().NotBeNull();
        gift!.GiverUserId.Should().Be(giver.Id);
        gift.RecipientUserId.Should().Be(recipient.Id);
        gift.CountsTowardContribution.Should().BeTrue();
        gift.CountsTowardGivingCapacity.Should().BeFalse();
        gift.Amount.Should().Be(10);

        var overage = await attack.Handle(
            new AttackSeaMonsterCommand(monster.Monster.Id, 20, platform.Id),
            CancellationToken.None);
        overage.Success.Should().BeFalse();

        var strangerAttack = await Attack(context, stranger.Id).Handle(
            new AttackSeaMonsterCommand(monster.Monster.Id, 5, platform.Id),
            CancellationToken.None);
        strangerAttack.Success.Should().BeFalse();

        var own = await Create(context, giver.Id).Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(crew.Id),
            AmountNeeded = 40
        }), CancellationToken.None);
        var selfAttack = await Attack(context, giver.Id).Handle(
            new AttackSeaMonsterCommand(own.Monster!.Id, 7, null),
            CancellationToken.None);
        selfAttack.Success.Should().BeTrue();
        selfAttack.Monster!.AmountRemaining.Should().Be(33);
        var selfGift = await context.Gifts.FindAsync(selfAttack.GiftId!.Value);
        selfGift!.CountsTowardContribution.Should().BeFalse();
        selfGift.CountsTowardGivingCapacity.Should().BeFalse();
        selfGift.GiverUserId.Should().Be(giver.Id);
        selfGift.RecipientUserId.Should().Be(giver.Id);
        selfGift.VerificationStatus.Should().Be(GiftVerificationStatus.Verified);
    }

    [Fact]
    public async Task FindTargets_RanksEmergencyThenLootThenVanquishProgress()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var ada = await AddUserAsync(context, "ada3");
        var bea = await AddUserAsync(context, "bea3");
        var crew = await AddCrewAsync(context, ada, "Rank Crew", "RANKCREW");
        await AddMemberAsync(context, bea, crew);

        context.SeaMonsters.AddRange(
            Monster(ada, "SlowLoot", 100, 100, 1, loot: 50m),
            Monster(bea, "EmergencyAlmost", 20, 5, 1, emergency: true, loot: 1m),
            Monster(ada, "Vanquishable", 10, 10, 2, loot: 2m));
        await context.SaveChangesAsync();

        var result = await new FindSeaMonsterTargetsQueryHandler(
                User(ada.Id),
                new CrewMembershipRepository(context),
                Repo(context),
                new EmergencyRequestRepository(context),
                Crypto(context),
                context)
            .Handle(new FindSeaMonsterTargetsQuery(10), CancellationToken.None);

        result.Success.Should().BeTrue();
        // Ranked EmergencyAlmost then Vanquishable; $10 covers EmergencyAlmost ($5) + part of Vanquishable — not SlowLoot.
        result.Items.Select(i => i.Name).Should().Equal("EmergencyAlmost", "Vanquishable");
    }

    [Fact]
    public void CoverWithGift_ReturnsOnlyPrefixThatGiftCanReach()
    {
        var owner = new User { Id = 1, Username = "o", Email = "o@x.com", PasswordHash = "h" };
        var ranked = new[]
        {
            Monster(owner, "First", 20, 10, 1),
            Monster(owner, "Second", 20, 15, 2),
            Monster(owner, "Third", 20, 20, 3)
        };

        SeaMonsterTargeting.CoverWithGift(ranked, 10).Select(m => m.Name).Should().Equal("First");
        SeaMonsterTargeting.CoverWithGift(ranked, 20).Select(m => m.Name).Should().Equal("First", "Second");
        SeaMonsterTargeting.CoverWithGift(ranked, 30).Select(m => m.Name).Should().Equal("First", "Second", "Third");
        SeaMonsterTargeting.CoverWithGift(ranked, 100).Select(m => m.Name).Should().Equal("First", "Second", "Third");
    }

    [Fact]
    public async Task Wealth_UsesMonthlyLoot_AndIgnoresNullLoot()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var ada = await AddUserAsync(context, "ada2");
        var left = await AddUserAsync(context, "left");
        var crewA = await AddCrewAsync(context, ada, "Crew A", "CREWAAAA");
        var crewB = await AddCrewAsync(context, ada, "Crew B", "CREWBBBB");
        var leftMembership = await AddMemberAsync(context, left, crewA);
        leftMembership.LeftAt = DateTime.UtcNow;
        context.SeaMonsters.AddRange(
            Monster(ada, "Active", 10, 10, 1, loot: 12.5m),
            Monster(ada, "Free", 10, 4, 2),
            Monster(ada, "Done", 10, 0, 3, loot: 3m, vanquishedAt: DateTime.UtcNow),
            Monster(left, "Gone", 10, 10, 1, loot: 99m));
        await context.SaveChangesAsync();

        var repo = Repo(context);
        var wealthA = await repo.WealthForCrewAsync(crewA.Id);
        var wealthB = await repo.WealthForCrewAsync(crewB.Id);

        wealthA.MonsterCount.Should().Be(2);
        wealthA.CaptiveWealth.Should().Be(12.5m);
        wealthA.VanquishedMonsterCount.Should().Be(1);
        wealthA.LiberatedWealth.Should().Be(3m);
        wealthB.Should().Be(wealthA);

        var adaWealth = await repo.WealthForUserAsync(ada.Id);
        adaWealth.Should().Be(wealthA);
        var leftWealth = await repo.WealthForUserAsync(left.Id);
        leftWealth.MonsterCount.Should().Be(1);
        leftWealth.CaptiveWealth.Should().Be(99m);
        leftWealth.VanquishedMonsterCount.Should().Be(0);
    }

    [Fact]
    public async Task NextAid_NoLongerEnrichesMonsterFields()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var user = await AddUserAsync(context, "next");
        context.SeaMonsters.AddRange(
            Monster(user, "Later", 10, 10, 4, loot: 9m),
            Monster(user, "First", 10, 8, 1));
        await context.SaveChangesAsync();

        var aid = new NextAidDto
        {
            RecipientName = user.Username,
            RecipientUserId = user.Id,
            Amount = 20,
            PlatformDisplayKind = NextAidPlatformDisplayKind.None
        };
        var mutualAid = new Mock<IMutualAidService>();
        mutualAid
            .Setup(service => service.GetNextAidAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(aid);

        var result = await new GetNextAidQueryHandler(
                HandlerTestFixture.CreateCurrentUserServiceMock(user.Id).Object,
                mutualAid.Object)
            .Handle(new GetNextAidQuery(), CancellationToken.None);

        result!.MonsterName.Should().BeNull();
        result.MonsterAmountRemaining.Should().BeNull();
    }

    [Fact]
    public async Task Targeting_RankHelper_PrefersEmergencyResolve()
    {
        var owner = new User { Id = 1, Username = "o", Email = "o@x.com", PasswordHash = "h" };
        var monsters = new[]
        {
            Monster(owner, "Looty", 100, 100, 1, loot: 40m),
            Monster(owner, "Emerg", 10, 10, 2, emergency: true, loot: 1m)
        };

        var ranked = SeaMonsterTargeting.Rank(monsters, 10);
        ranked.Select(m => m.Name).Should().Equal("Emerg", "Looty");
    }

    [Fact]
    public async Task TreasureMap_DropsMinimum_HasOwnPriorities_AndIsExcludedFromWealth()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var user = await AddUserAsync(context, "mapper");
        var crew = await AddCrewAsync(context, user, "Map Crew", "MAPCREW1");
        var create = Create(context, user.Id);

        var monster = await create.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Encrypted = Enc(crew.Id),
            AmountNeeded = 50,
            Priority = 1,
            MonthlyLootAmount = 4
        }), CancellationToken.None);
        var map = await create.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Kind = SeaMonsterKind.TreasureMap,
            Encrypted = Enc(crew.Id),
            AmountNeeded = 30,
            Priority = 1,
            MinimumMonthlyPayment = 10,
            MonthlyLootAmount = 25
        }), CancellationToken.None);

        monster.Success.Should().BeTrue();
        map.Success.Should().BeTrue();
        map.Message.Should().Be("Treasure map charted.");
        map.Monster!.Kind.Should().Be(SeaMonsterKind.TreasureMap);
        map.Monster.MinimumMonthlyPayment.Should().BeNull();
        map.Monster.MonthlyLootAmount.Should().Be(25m);

        var autoMap = await create.Handle(new CreateSeaMonsterCommand(new CreateSeaMonsterRequest
        {
            Kind = SeaMonsterKind.TreasureMap,
            Encrypted = Enc(crew.Id),
            AmountNeeded = 5
        }), CancellationToken.None);
        autoMap.Monster!.Priority.Should().Be(2);

        var updated = await Update(context, user.Id).Handle(
            new UpdateSeaMonsterCommand(map.Monster.Id, new JsonObject { ["minimumMonthlyPayment"] = 9 }),
            CancellationToken.None);
        updated.Monster!.MinimumMonthlyPayment.Should().BeNull();
        updated.Message.Should().Be("Treasure map updated.");

        var wealth = await Repo(context).WealthForCrewAsync(crew.Id);
        wealth.MonsterCount.Should().Be(1);
        wealth.CaptiveWealth.Should().Be(4m);
    }

    [Fact]
    public async Task ListCrew_MixesKindsInSearchRankOrder_AndVoyageWording()
    {
        await using var context = await TestDbContextFactory.CreateSqliteAsync();
        var ada = await AddUserAsync(context, "ada4");
        var bea = await AddUserAsync(context, "bea4");
        var crew = await AddCrewAsync(context, ada, "Mix Crew", "MIXCREW1");
        await AddMemberAsync(context, bea, crew);
        var platform = new CrewPaymentPlatform { CrewId = crew.Id, Name = "Cash" };
        context.CrewPaymentPlatforms.Add(platform);
        var map = Monster(bea, "Garden", 500, 500, 1, loot: 30m);
        map.Kind = SeaMonsterKind.TreasureMap;
        context.SeaMonsters.AddRange(
            Monster(ada, "Small", 5, 5, 1),
            map,
            Monster(bea, "Emergency", 900, 900, 2, emergency: true));
        await context.SaveChangesAsync();

        var result = await ListCrew(context, ada.Id)
            .Handle(new ListCrewSeaMonstersQuery(), CancellationToken.None);

        result.Items.Select(i => i.Name).Should().Equal("Emergency", "Garden", "Small");
        result.Items[1].Kind.Should().Be(SeaMonsterKind.TreasureMap);

        var voyage = await Attack(context, ada.Id).Handle(
            new AttackSeaMonsterCommand(map.Id, 50, platform.Id),
            CancellationToken.None);
        voyage.Success.Should().BeTrue();
        voyage.Message.Should().Be("Voyage recorded.");
        voyage.Attack!.Kind.Should().Be(SeaMonsterKind.TreasureMap);
        voyage.Monster!.AmountRemaining.Should().Be(450);
        (await Repo(context).ListAttacksForGiftAsync(voyage.GiftId!.Value))
            .Single().Kind.Should().Be(SeaMonsterKind.TreasureMap);
    }

    private static SeaMonsterRepository Repo(ApplicationDbContext context) => new(context);

    private static CryptoRepository Crypto(ApplicationDbContext context) => new(context);

    private static SeaMonsterEncryptedContentRequest Enc(int? crewId, string tag = "x") => new()
    {
        OwnerCopy = new SeaMonsterEncryptedContentDto { KeyVersion = 1, Nonce = "n-own", Ciphertext = $"owner-{tag}" },
        CrewCopy = crewId is null
            ? null
            : new SeaMonsterEncryptedContentDto { CrewId = crewId, KeyVersion = 2, Nonce = "n-crew", Ciphertext = $"crew-{tag}" }
    };

    private static JsonObject EncNode(int? crewId, string tag) =>
        (JsonObject)JsonSerializer.SerializeToNode(Enc(crewId, tag), JsonSerializerOptions.Web)!;

    private static CreateSeaMonsterCommandHandler Create(ApplicationDbContext context, int userId) =>
        new(User(userId), new CrewMembershipRepository(context), Repo(context), Crypto(context), context);

    private static UpdateSeaMonsterCommandHandler Update(ApplicationDbContext context, int userId) =>
        new(User(userId), new CrewMembershipRepository(context), Repo(context), Crypto(context), context);

    private static ListSeaMonstersQueryHandler List(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            Repo(context),
            new EmergencyRequestRepository(context),
            Crypto(context),
            context);

    private static ListCrewSeaMonstersQueryHandler ListCrew(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            Repo(context),
            new EmergencyRequestRepository(context),
            Crypto(context),
            context);

    private static AttackSeaMonsterCommandHandler Attack(ApplicationDbContext context, int userId) =>
        new(
            User(userId),
            new CrewMembershipRepository(context),
            Repo(context),
            new GiftRepository(context),
            new CrewPaymentPlatformRepository(context),
            Crypto(context),
            context);

    private static ICurrentUserService User(int userId) =>
        HandlerTestFixture.CreateCurrentUserServiceMock(userId).Object;

    private static SeaMonster Monster(
        User user,
        string name,
        decimal needed,
        decimal remaining,
        int priority,
        decimal? minimum = null,
        decimal? loot = null,
        bool emergency = false,
        DateTime? vanquishedAt = null) =>
        new()
        {
            UserId = user.Id,
            Name = name,
            AmountNeeded = needed,
            AmountRemaining = remaining,
            MinimumMonthlyPayment = minimum,
            MonthlyLootAmount = loot,
            IsEmergency = emergency,
            Priority = priority,
            IsVanquished = vanquishedAt != null,
            CreatedAt = DateTime.UtcNow,
            VanquishedAt = vanquishedAt
        };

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

    private static async Task<Crew> AddCrewAsync(ApplicationDbContext context, User owner, string name, string joinCode)
    {
        var crew = new Crew
        {
            Name = name,
            MaxSize = 8,
            Privacy = CrewPrivacy.Public,
            Scope = CrewScope.Online,
            JoinCode = joinCode,
            CreatedByUserId = owner.Id,
            CreatedAt = DateTime.UtcNow
        };
        context.Crews.Add(crew);
        await context.SaveChangesAsync();
        await AddMemberAsync(context, owner, crew);
        return crew;
    }

    private static async Task<CrewMembership> AddMemberAsync(ApplicationDbContext context, User user, Crew crew)
    {
        var membership = new CrewMembership
        {
            UserId = user.Id,
            CrewId = crew.Id,
            JoinedAt = DateTime.UtcNow
        };
        context.CrewMemberships.Add(membership);
        await context.SaveChangesAsync();
        return membership;
    }
}
