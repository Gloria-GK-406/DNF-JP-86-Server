using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class BossTowerDomainServiceTests
{
    /// <summary>
    /// The tower writes each member's seat, and the participation its entry claims, to the activity store with the
    /// run itself: seen inside the entry, gone with an entry rolled back, and dropped for a member who leaves while the
    /// one who stays keeps it under its own session.
    /// </summary>
    [Fact]
    [Trait("Category", "Unit")]
    public async Task Each_members_seat_is_in_the_activity_store_exactly_while_the_run_seats_it()
    {
        await TestGameplay.RunAsync(async () =>
        {
            using var f = Fixture(); f.SetLevel(65); await f.Seed(65, 2749110, 3);
            var peer = await AddMember(f, 2);
            var tower = Tower(f);
            var activities = f.Services.GetRequiredService<CharacterActivityStore>();
            const CharacterActivity Held = CharacterActivity.BossTowerSeat | CharacterActivity.BossTowerDungeon;
            CharacterActivity Of(SelectedSessionIdentity session) => activities.ReadCharacter(session.CharacterId, Held);

            await using (Scope(f).Begin())
            {
                Assert.NotNull((await tower.EnterAsync([new(f.Session, 0), new(peer, 1)], f.Session, 42, default)).Run);
                Assert.Equal((Held, Held), (Of(f.Session), Of(peer)));
            }
            Assert.Equal((CharacterActivity.None, CharacterActivity.None), (Of(f.Session), Of(peer)));

            var run = (await tower.EnterAsync([new(f.Session, 0), new(peer, 1)], f.Session, 42, default)).Run!;
            Assert.Equal((Held, Held), (Of(f.Session), Of(peer)));
            Assert.Equal(Held, activities.Read(peer, Held));

            await TestEffectFootprints.Run(run.Members.Select(member => member.Session),
                cap => tower.LeaveAsync(Context(run, f.Session), false, cap, default));
            Assert.Equal((CharacterActivity.None, Held), (Of(f.Session), Of(peer)));
        });
    }
}
