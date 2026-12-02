using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.Marriage.MarriageHarness;

namespace Dfo.Server.Application.Tests.Marriage;

/// <summary>Characterization of P25 (spec-005 TASK-01): the growth capsules' own run check.</summary>
public sealed partial class MarriageHousingTests
{
    /// <summary>
    /// P25, A5 and A11: only the run is asked, and the refusal code depends on the action (-6 make, -7 give, -8 take).
    /// A participation without a run is not refused here. Take answers -8 outside the couple's room anyway, so only
    /// make and give have a control that tells the run check apart.
    /// </summary>
    [Fact]
    public async Task P25_an_ordinary_run_refuses_every_capsule_action_and_a_participation_alone_does_not()
    {
        await using var w = await MarriedAsync(); var f = w.F;
        var service = f.Services.GetRequiredService<IMarriageCapsuleDomainService>();
        var accounts = new[] { f.Session.AccountId, w.Peer.AccountId }.OrderBy(x => x.Value).ToArray();
        async Task<int> Act(MarriageCapsuleAction action) => (await InTx(f, () => TestEffectFootprints.Run(f.Session,
            footprint => service.CapsuleAsync(f.Session, action, accounts, footprint, default)), commit: false)).Status;

        Assert.Equal(-4, await Act(MarriageCapsuleAction.Make));
        Assert.Equal(-4, await Act(MarriageCapsuleAction.Give));
        await TestGameplay.RunAsync(f.Services, () =>
            DungeonAdmissionCharacterizationTests.Claim(f.Services, f.Session.CharacterId, DungeonParticipationMode.Ordinary));
        Assert.Equal(-4, await Act(MarriageCapsuleAction.Make));
        Assert.Equal(-4, await Act(MarriageCapsuleAction.Give));

        await TestGameplay.RunAsync(f.Services, () =>
            DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, f.Session.CharacterId));

        Assert.Equal(-6, await Act(MarriageCapsuleAction.Make));
        Assert.Equal(-7, await Act(MarriageCapsuleAction.Give));
        Assert.Equal(-8, await Act(MarriageCapsuleAction.Take));
    }
}
