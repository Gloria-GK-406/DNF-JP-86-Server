using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// However a session leaves -- its connection closing, a return to selection, or a selection that replaces it on the
/// same or another connection -- the activity store no longer answers anything that session held, asked by session or
/// by character, while the other current sessions' activities stay.
/// </summary>
/// <remarks>
/// The entries are written to the store directly, so no owner's release is what lets go of them; a step that fails
/// and leaves its owner holding is the departure coordinator's own case
/// (<c>SessionDepartureCoordinatorTests.The_end_removes_the_leavers_activities_alone_even_when_steps_and_the_rest_of_the_end_fail</c>).
/// </remarks>
[Trait("Category", "Unit")]
public sealed class ActivityDepartureTests
{
    public enum Entry { Disconnect, ReturnToSelection, SameConnectionSwitch, CrossConnectionDisplacement }

    private static readonly CharacterId PreviousCharacter = new(500);

    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    [InlineData(Entry.SameConnectionSwitch)]
    [InlineData(Entry.CrossConnectionDisplacement)]
    public async Task Leaving_ends_what_the_session_held_and_preserves_activities_of_other_current_sessions(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        SelectedSessionIdentity leaver = null!, peer = null!;
        await world.RunAsync(() =>
        {
            leaver = world.Enter(SelectingAccount, PreviousCharacter, "Game:leaver", world.Area);
            peer = world.Enter(11, "Game:peer", world.Area);
        });
        await world.RunAsync(() =>
        {
            world.Activities.Hold(TradeAccepted | RaidRecruitment | ExpertStoreOfSession, leaver, ActivityWrite.Immediate);
            world.Activities.Hold(OrdinaryDungeon | DuelSeat | PracticeDuelSeat, leaver.CharacterId, leaver, ActivityWrite.Immediate);
            world.Activities.Hold(TradeAccepted, peer, ActivityWrite.Immediate);
            world.Activities.Hold(BossTowerSeat, peer.CharacterId, peer, ActivityWrite.Immediate);
        });
        var all = CharacterActivityReading.All;
        Assert.Equal(TradeAccepted | RaidRecruitment | ExpertStoreOfSession | OrdinaryDungeon | DuelSeat | PracticeDuelSeat,
            world.Activities.Read(leaver, all));

        await LeaveAsync(world, leaver, entry);

        Assert.False(world.Sessions.IsInWorld(leaver));
        Assert.Equal(None, world.Activities.Read(leaver, all));
        Assert.Equal(None, world.Activities.ReadCharacter(leaver.CharacterId, CharacterActivityKeys.ByCharacter));
        Assert.Equal(TradeAccepted | BossTowerSeat, world.Activities.Read(peer, all));
        Assert.Equal(BossTowerSeat, world.Activities.ReadCharacter(peer.CharacterId, CharacterActivityKeys.ByCharacter));
        if (entry is Entry.SameConnectionSwitch or Entry.CrossConnectionDisplacement)
        {
            // The selection that replaced the leaver holds nothing it did not take itself.
            var current = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
            Assert.Equal(SelectedCharacter, current.CharacterId);
            Assert.Equal(None, world.Activities.Read(current, all));
        }
    }

    private static async Task LeaveAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver, Entry entry)
    {
        switch (entry)
        {
            case Entry.Disconnect:
                await world.DisconnectAsync(leaver);
                break;
            case Entry.ReturnToSelection:
                await world.ReturnToSelectionAsync(leaver);
                break;
            case Entry.SameConnectionSwitch:
                await world.SelectAsync(world.ConnectionOf(leaver));
                break;
            case Entry.CrossConnectionDisplacement:
                NetworkConnectionContext next = null!;
                await world.RunAsync(() => next = world.Connect("Game:next", SelectingAccount));
                await world.SelectAsync(next);
                break;
        }
        await world.Xo.SettledAsync();
    }
}
