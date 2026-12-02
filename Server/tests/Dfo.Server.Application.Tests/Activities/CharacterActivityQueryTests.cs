using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;
using TownWorld = Dfo.Server.Application.Tests.Sessions.TownAdmissionCharacterizationWorld;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// spec-005 AC-003 against the real owners: every kind is held, and only it, once its owner's own public write takes the
/// occupancy, and not before; an older session of the character holds nothing; a writable transaction's staged
/// occupancy is seen inside it and gone after it rolls back.
/// </summary>
/// <remarks>
/// The world is the one TASK-02 characterized the town and social points in (<see cref="TownWorld"/>), and the towers'
/// that TASK-01 used. Every service comes from the container. SQLite, so not <c>Category=Unit</c>.
/// </remarks>
public sealed class CharacterActivityQueryTests
{
    private const int BossTicket = 2749110, IllusionTicket = 4183, IllusionTower = 11001;

    [Theory]
    [InlineData(DungeonParticipationMode.Ordinary, OrdinaryDungeon)]
    [InlineData(DungeonParticipationMode.IllusionTower, IllusionTowerDungeon)]
    [InlineData(DungeonParticipationMode.BossTower, BossTowerDungeon)]
    public async Task A_participation_is_its_modes_kind(DungeonParticipationMode mode, CharacterActivity kind)
    {
        using var world = new TownWorld();
        var session = world.Join();
        Assert.Equal(None, Of(world, session));

        await world.Run(() => DungeonAdmissionCharacterizationTests.Claim(world.Services, session.CharacterId, mode));

        Assert.Equal(kind, Of(world, session));
    }

    /// <summary>A run claims the ordinary participation as its entry does, so the two are held together.</summary>
    [Fact]
    public async Task An_ordinary_run_is_held_with_its_participation()
    {
        using var world = new TownWorld();
        var session = world.Join();
        Assert.Equal(None, Of(world, session));

        await world.Run(() => DungeonAdmissionCharacterizationTests.BeginRun(world.Services, session.AccountId, session.CharacterId));

        Assert.Equal(OrdinaryRun | OrdinaryDungeon, Of(world, session));
    }

    [Fact]
    public async Task A_duel_room_seat_is_a_duel_seat_and_a_practice_room_seat_is_both_seat_kinds()
    {
        using var world = new TownWorld();
        var duelist = world.Join(port: TownWorld.DuelPort);
        var practising = world.Join(port: TownWorld.DuelPort);
        Assert.Equal((None, None), (Of(world, duelist), Of(world, practising)));

        await world.Commit(() => world.SeatHere(duelist));
        await world.Commit(() => Seat(world, practising, PvpBattleMode.Practice));

        Assert.Equal(DuelSeat, Of(world, duelist));
        Assert.Equal(DuelSeat | PracticeDuelSeat, Of(world, practising));
    }

    [Fact]
    public void A_trade_is_held_by_both_sides_and_split_by_acceptance()
    {
        using var world = new TownWorld();
        var (inviter, invitee, accepting, accepted) = (world.Join(), world.Join(), world.Join(), world.Join());
        Assert.Equal(None, Of(world, inviter));

        world.Trade(inviter, invitee, accepted: false);
        world.Trade(accepting, accepted, accepted: true);

        Assert.Equal((TradeUnaccepted, TradeUnaccepted), (Of(world, inviter), Of(world, invitee)));
        Assert.Equal((TradeAccepted, TradeAccepted), (Of(world, accepting), Of(world, accepted)));
    }

    [Fact]
    public async Task A_street_assault_invitation_and_battle_are_held_by_both_sides()
    {
        using var world = new TownWorld();
        var (inviter, invitee, fighter, opponent) = (world.Join(), world.Join(), world.Join(), world.Join());
        Assert.Equal(None, Of(world, inviter));

        Assert.True(await world.InviteToAssault(inviter, invitee));
        await world.OpenBattle(fighter, opponent);

        Assert.Equal((CharacterActivity.StreetAssaultInvitation, CharacterActivity.StreetAssaultInvitation), (Of(world, inviter), Of(world, invitee)));
        Assert.Equal((CharacterActivity.StreetAssaultBattle, CharacterActivity.StreetAssaultBattle), (Of(world, fighter), Of(world, opponent)));
    }

    [Fact]
    public async Task A_private_stall_is_held_by_its_owner()
    {
        using var world = new TownWorld();
        var (owner, visitor) = (world.Join(), world.Join());
        Assert.Equal(None, Of(world, owner));

        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(owner));

        Assert.Equal((PrivateStall, None), (Of(world, owner), Of(world, visitor)));
    }

    /// <summary>A store opened by the session is both kinds; one held under another session of the character is only the character's.</summary>
    [Fact]
    public async Task An_expert_store_is_asked_by_session_and_by_character()
    {
        using var world = new TownWorld();
        var (opening, holding) = (world.Join(), world.Join());
        Assert.Equal(None, Of(world, opening));

        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(opening));
        world.HoldExpertStore(TownWorld.AnotherSessionOf(holding));

        Assert.Equal(ExpertStoreOfSession | ExpertStoreOfCharacter, Of(world, opening));
        Assert.Equal(ExpertStoreOfCharacter, Of(world, holding));
    }

    [Fact]
    public void A_raid_recruitment_is_held_by_its_leader_and_members()
    {
        using var world = new TownWorld();
        var (leader, member, outsider) = (world.Join(), world.Join(), world.Join());
        Assert.Equal(None, Of(world, leader));

        world.Recruit(leader, member);

        Assert.Equal((RaidRecruitment, RaidRecruitment, None), (Of(world, leader), Of(world, member), Of(world, outsider)));
    }

    [Fact]
    public async Task Tower_seats_are_held_with_the_towers_participation()
    {
        using var f = await TowerFixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Equal(None, Of(f.Services, f.Session));

            Assert.Null((await UseCaseDungeons.Illusion(f.Services).EnterAsync([new(f.Session, 0)], f.Session, 42, default, IllusionTower)).Rejection);

            Assert.Equal(IllusionTowerSeat | IllusionTowerDungeon, Of(f.Services, f.Session));
        });

        using var g = await TowerFixture();
        await TestGameplay.RunAsync(g.Services, async () =>
        {
            Assert.Null((await UseCaseDungeons.Boss(g.Services).EnterAsync([new(g.Session, 1)], g.Session, 42, default)).Rejection);

            Assert.Equal(BossTowerSeat | BossTowerDungeon, Of(g.Services, g.Session));
        });
    }

    /// <summary>
    /// RQ-002: the character's next session holds what it holds; the session it replaced, asked by the same character,
    /// holds nothing, though the owners keyed by character would still answer it.
    /// </summary>
    [Fact]
    public async Task A_session_its_account_has_replaced_holds_nothing()
    {
        using var world = new TownWorld();
        var older = world.Join();
        var current = Reselect(world, older);
        Assert.NotEqual(older, current);

        await world.Run(() => DungeonAdmissionCharacterizationTests.Claim(world.Services, current.CharacterId, DungeonParticipationMode.Ordinary));
        world.HoldExpertStore(current);

        Assert.Equal(OrdinaryDungeon | ExpertStoreOfSession | ExpertStoreOfCharacter, Of(world, current));
        Assert.Equal(None, Of(world, older));
        var admission = world.Get<ICharacterActivityAdmission>();
        Assert.Equal(OrdinaryDungeon, world.Run(() => admission.Conflict(ActivityAdmission.TownItemAction, current)));
        Assert.Null(world.Run(() => admission.Conflict(ActivityAdmission.TownItemAction, older)));
    }

    /// <summary>
    /// RQ-002: inside a writable transaction the query sees what the owners staged there, as the judgement asking them at
    /// that moment does; after it rolls back nothing is held.
    /// </summary>
    [Fact]
    public async Task Inside_a_writable_transaction_staged_occupancy_is_seen_and_gone_after_rollback()
    {
        using var world = new TownWorld();
        var seated = world.Join(port: TownWorld.DuelPort);
        var claiming = world.Join();

        var inside = await world.RolledBack(async () =>
        {
            await world.SeatHere(seated);
            Assert.True(world.Get<IDungeonParticipationDomainService>().TryClaim(
                [claiming.CharacterId], new(DungeonParticipationMode.BossTower, Guid.NewGuid())));
            return (Of(world.Services, seated), Of(world.Services, claiming));
        });

        Assert.Equal((DuelSeat, BossTowerDungeon), inside);
        Assert.Equal((None, None), (Of(world, seated), Of(world, claiming)));
    }

    /// <summary>The admission answers from the same owners: the first held conflict in row order, and nothing outside the row.</summary>
    [Fact]
    public async Task The_admission_answers_the_first_held_conflict_of_the_row()
    {
        using var world = new TownWorld();
        var (session, partner) = (world.Join(), world.Join());
        world.Trade(session, partner, accepted: true);
        var admission = world.Get<ICharacterActivityAdmission>();
        Assert.Equal(TradeAccepted, world.Run(() => admission.Conflict(ActivityAdmission.CareerChange, session)));

        await world.Run(() => DungeonAdmissionCharacterizationTests.Claim(world.Services, session.CharacterId, DungeonParticipationMode.Ordinary));

        Assert.Equal(OrdinaryDungeon, world.Run(() => admission.Conflict(ActivityAdmission.CareerChange, session)));
        Assert.Equal(TradeAccepted, world.Run(() => admission.Conflict(ActivityAdmission.StreetAssaultInvitation, session)));
        Assert.Null(world.Run(() => admission.Conflict(ActivityAdmission.StackableItemUse, session)));
        Assert.Null(world.Run(() => admission.Conflict(ActivityAdmission.PartyRun, session)));
    }

    private static CharacterActivity Of(TownWorld world, SelectedSessionIdentity session) =>
        world.Run(() => Of(world.Services, session));

    private static CharacterActivity Of(IServiceProvider services, SelectedSessionIdentity session) =>
        services.GetRequiredService<ICharacterActivityQuery>().Of(session);

    private static async Task<PvpRoomSnapshot> Seat(TownWorld world, SelectedSessionIdentity owner, PvpBattleMode mode)
    {
        var outcome = await world.Get<IPvpRoomDomainService>().CreateAsync(
            new PvpRoomCreation(owner, 0, [0x41, 0x42], null, 1, mode), default);
        return Assert.IsType<PvpRoomOutcome.Changed>(outcome).After!;
    }

    /// <summary>The character selected again on the same connection under its next generation, as a reselection makes it.</summary>
    private static SelectedSessionIdentity Reselect(TownWorld world, SelectedSessionIdentity older) => world.Run(() =>
    {
        var registry = world.Get<OnlineStateRegistry>();
        Assert.True(registry.TryGetByConnection(older.ConnectionId, out var user));
        var current = older with { ConnectionGeneration = user!.Generation };
        Assert.Equal(older, registry.Select(current));
        registry.EnterWorld(current);
        Assert.Equal(current, world.Get<ISelectedSessionDomainService>().Find(current.AccountId));
        return current;
    });

    /// <summary>The towers as TASK-01 characterized them: the boss tower fixture with the illusion tower's synthetic rules beside it.</summary>
    private static async Task<ShopFixture> TowerFixture()
    {
        var boss = new BossTowerDomainServiceTests.Rules();
        var f = BossTowerDomainServiceTests.Fixture(boss, configure: s =>
        {
            s.AddSingleton<IIllusionTowerRuleService>(new IllusionTowerDomainServiceTests.Rules());
            s.AddSingleton<IDungeonAdmissionRuleService>(new BossOnlyAdmission(boss));
        });
        f.SetLevel(65);
        await f.Seed(65, BossTicket, 3);
        await f.Seed(67, IllusionTicket, 2);
        return f;
    }

    private sealed class BossOnlyAdmission(BossTowerDomainServiceTests.Rules boss) : IDungeonAdmissionRuleService
    {
        public ValueTask<DungeonAdmissionDefinition?> GetAsync(int dungeonId, CancellationToken ct) =>
            dungeonId == 3505 ? boss.GetAsync(dungeonId, ct) : ValueTask.FromResult<DungeonAdmissionDefinition?>(null);
        public ValueTask<IReadOnlySet<int>> OrdinaryOpeningQuestsAsync(DungeonAdmissionDefinition definition, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
