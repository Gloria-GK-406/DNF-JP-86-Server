using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.MarriageProposal;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.Marriage.MarriageHarness;

namespace Dfo.Server.Application.Tests.Marriage;

public sealed class MarriageDivorceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Forced_divorce_charges_once_and_closes_the_marriage_with_the_partner_online_or_offline(bool online)
    {
        var sender = new MarriageCeremonyHandlerTests.RecordingSender();
        await using var world = await MarriedAsync(sender);
        var f = world.F;
        if (!online) GoOffline(f, world.Peer);

        await RequestAsync(f, 0, 6);
        await RequestAsync(f, 0, 6);

        Assert.Equal(new[] { 0, -1 }, sender.Deliveries.SelectMany(x => x.RequiredDirectMessages)
            .OfType<WeddingProposalAck>().Select(x => x.Status));
        Assert.Equal(online ? 2 : 1, DivorceNotifications(sender));
        Assert.Equal(1_500_000, Gold(f, 71));
        Assert.Equal(2_000_000, Gold(f, 72));
        AssertClosed(world);

        var divorced = f.Services.GetRequiredService<IMarriageDivorceDomainStore>();
        var now = world.Clock.GetUtcNow();
        Assert.True(await divorced.IsCoolingDownAsync(f.Session.CharacterId, now, default));
        Assert.True(await divorced.IsCoolingDownAsync(world.Peer.CharacterId, now, default));
        Assert.False(await divorced.IsCoolingDownAsync(f.Session.CharacterId, now.AddDays(1), default));
    }

    [Fact]
    public async Task Agreement_requires_the_bound_spouse_and_neither_refusal_nor_acceptance_charges_gold()
    {
        var sender = new MarriageCeremonyHandlerTests.RecordingSender();
        await using var world = await MarriedAsync(sender);
        var f = world.F;
        f.Sql("UPDATE character_stats SET carried_gold=0 WHERE character_id=71");
        var outsider = AddCharacter(f, 3, 73, 0);

        await RequestAsync(f, outsider.WireUserId, 7);
        Assert.Equal(-1, Assert.IsType<WeddingProposalAck>(Assert.Single(sender.Deliveries[^1].RequiredDirectMessages)).Status);
        await RequestAsync(f, world.Peer.WireUserId, 7);
        Assert.Contains(new WeddingProposalNotification(f.Session.WireUserId, 7), Targets(sender));
        await RespondAsync(f, outsider, 0);
        Assert.Equal(1, f.Scalar("SELECT count(*) FROM marriage_divorce_invitations"));
        await RespondAsync(f, world.Peer, 1);
        Assert.Contains(new WeddingResponseNotification(world.Peer.WireUserId, 1, 7), Targets(sender));
        Assert.Equal((int)MarriageStage.Married, f.Scalar("SELECT stage FROM marriage_relations"));

        await RequestAsync(f, world.Peer.WireUserId, 7);
        await RespondAsync(f, world.Peer, 0);
        Assert.Contains(new WeddingResponseNotification(world.Peer.WireUserId, 0, 7), Targets(sender));
        Assert.Equal(2, DivorceNotifications(sender));
        Assert.Equal(0, Gold(f, 71));
        Assert.Equal(2_000_000, Gold(f, 72));
        AssertClosed(world);
    }

    [Fact]
    public async Task Insufficient_gold_and_expired_agreement_leave_the_marriage_intact()
    {
        var sender = new MarriageCeremonyHandlerTests.RecordingSender();
        await using var world = await MarriedAsync(sender);
        var f = world.F;
        f.Sql("UPDATE character_stats SET carried_gold=499999 WHERE character_id=71");
        await RequestAsync(f, 0, 6);
        Assert.Equal(-7, Assert.IsType<WeddingProposalAck>(Assert.Single(sender.Deliveries[^1].RequiredDirectMessages)).Status);
        await RequestAsync(f, world.Peer.WireUserId, 7);
        world.Clock.Now += TimeSpan.FromMinutes(2);
        await RespondAsync(f, world.Peer, 0);

        Assert.Contains(new WeddingResponseNotification(world.Peer.WireUserId, 2, 7), Targets(sender));
        Assert.Equal(0, DivorceNotifications(sender));
        Assert.Equal((int)MarriageStage.Married, f.Scalar("SELECT stage FROM marriage_relations"));
        Assert.Equal(499_999, Gold(f, 71));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM marriage_divorce_invitations"));
    }

    [Fact]
    public async Task A_failed_close_rolls_back_forced_divorce_payment()
    {
        var sender = new MarriageCeremonyHandlerTests.RecordingSender();
        await using var world = await MarriedAsync(sender);
        var f = world.F;
        f.Sql("""
            CREATE TRIGGER block_divorce BEFORE UPDATE OF stage ON marriage_relations WHEN NEW.stage=5
            BEGIN SELECT RAISE(ABORT,'test divorce failed'); END;
            """);
        var divorce = f.Services.GetRequiredService<IMarriageDivorceDomainService>();

        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => InTx(f, () => divorce.ForceAsync(f.Session, default)));

        Assert.Equal((int)MarriageStage.Married, f.Scalar("SELECT stage FROM marriage_relations"));
        Assert.Equal(2_000_000, Gold(f, 71));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM marriage_divorce_cooldowns"));
    }

    private static async Task<MarriageHarness.World> MarriedAsync(IGameMessageSender sender)
    {
        var world = await ChurchTownAsync(Tier0(), services => services.AddSingleton(sender));
        var f = world.F;
        try
        {
            var (ceremony, room) = await PreparedAsync(world);
            foreach (var actor in new[] { f.Session, world.Peer }) Arrive(f, actor, room);
            world.Clock.Now = room.ReadyUntil;
            Assert.Equal(MarriageWeddingPhase.Completed, (await InTx(f, () => Venue(f).AdvanceAsync(ceremony.Id, default)))!.Wedding.Phase);
            f.Sql("UPDATE character_stats SET carried_gold=2000000 WHERE character_id IN (71,72)");
            foreach (var actor in new[] { f.Session, world.Peer }) MoveTo(f, actor, 2, 1);
            return world;
        }
        catch
        {
            await world.DisposeAsync();
            throw;
        }
    }

    private static IEnumerable<IGameServerMessage> Targets(MarriageCeremonyHandlerTests.RecordingSender sender) =>
        sender.Deliveries.SelectMany(x => x.BestEffortTargets).SelectMany(x => x.OrderedMessages);

    private static int DivorceNotifications(MarriageCeremonyHandlerTests.RecordingSender sender) =>
        Targets(sender).Concat(sender.Deliveries.SelectMany(x => x.RequiredDirectMessages)).OfType<WeddingDivorceNotification>().Count();

    private static ValueTask RequestAsync(LearningFixture f, uint target, byte action) =>
        new WeddingProposalHandler(f.Services.GetRequiredService<Dfo.Server.Application.Commands.ICommandBus>())
            .HandleAsync(MarriageTestCommands.Dispatch(f.Services, f.Session),
                new WeddingProposalRequest(GameMessageMetadata.Empty, target, action, 0, 0), default);

    private static ValueTask RespondAsync(LearningFixture f, SelectedSessionIdentity actor, byte outcome) =>
        new WeddingResponseHandler(f.Services.GetRequiredService<Dfo.Server.Application.Commands.ICommandBus>())
            .HandleAsync(MarriageTestCommands.Dispatch(f.Services, actor),
                new WeddingResponseRequest(GameMessageMetadata.Empty, 0, 7, 0, 0, outcome), default);

    private static int Gold(LearningFixture f, int character) =>
        f.Scalar($"SELECT carried_gold FROM character_stats WHERE character_id={character}");

    private static void AssertClosed(MarriageHarness.World world)
    {
        var f = world.F;
        Assert.Equal((int)MarriageStage.Closed, f.Scalar("SELECT stage FROM marriage_relations"));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM marriage_proposal_participants WHERE active=1"));
        Assert.Equal(2, f.Scalar("SELECT count(*) FROM marriage_divorce_cooldowns"));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM marriage_divorce_invitations"));
        Assert.Equal(1, f.Scalar("SELECT count(*) FROM marriage_housing_rooms"));
        Assert.Empty(world.Logs.Cleared[71]);
        Assert.Empty(world.Logs.Cleared[72]);
    }
}
