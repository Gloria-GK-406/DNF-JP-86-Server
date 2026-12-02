using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Data.World;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Pvp;

/// <summary>The duel rooms write their seats to the activity store with the room changes they stage.</summary>
[Trait("Category", "Unit")]
public sealed class PvpRoomActivityStoreTests
{
    private const CharacterActivity Seats = DuelSeat | PracticeDuelSeat;

    [Fact]
    public async Task A_seat_is_in_the_store_exactly_while_a_room_seats_it_and_never_from_a_change_that_rolled_back()
    {
        var f = new PvpRoomFixture();
        var owner = f.Join(1);
        var guest = f.Join(2);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            f.Run(() => f.Rooms.CreateAsync(PvpRoomFixture.Creation(owner), default), new PvpRoomFixture.FailingWrite()));
        Assert.Equal(None, Seated(f, owner));

        // Seen inside the transaction that seats it.
        Assert.Equal(DuelSeat, await f.Run(async () =>
        {
            await f.Rooms.CreateAsync(PvpRoomFixture.Creation(owner), default);
            return Seated(f, owner);
        }));
        var room = f.Rooms.FindSeated(owner.CharacterId)!;
        await f.EnterAsync(guest, room);
        Assert.Equal((DuelSeat, DuelSeat), (Seated(f, owner), Seated(f, guest)));

        await f.Commit(rooms => rooms.DepartAsync(guest, PvpDepartureReason.Disconnected, default));
        Assert.Equal((DuelSeat, None), (Seated(f, owner), Seated(f, guest)));
        await f.Commit(rooms => rooms.DepartAsync(owner, PvpDepartureReason.Disconnected, default));
        Assert.Null(f.Rooms.FindSeated(owner.CharacterId));
        Assert.Equal(None, Seated(f, owner));
    }

    [Fact]
    public async Task A_practice_room_seat_holds_both_seat_kinds_under_the_seated_session()
    {
        var f = new PvpRoomFixture();
        var owner = f.Join(1);

        await f.CreateAsync(owner, PvpBattleMode.Practice);

        Assert.Equal(Seats, Seated(f, owner));
        Assert.Equal(Seats, f.Activities.Read(owner, Seats));
    }

    private static CharacterActivity Seated(PvpRoomFixture f, SelectedSessionIdentity session) =>
        f.Activities.ReadCharacter(session.CharacterId, Seats);
}
