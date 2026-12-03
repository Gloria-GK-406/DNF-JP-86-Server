using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

/// <summary>
/// Turns whichever authoritative runtime fact just changed into the one shared clear transition.
/// </summary>
public sealed class DungeonClearDomainService(
    IDungeonRunSettlementDomainService runs,
    IMonsterKillDomainService rooms,
    IDungeonSettlementRuleService settlementRules,
    IGuildMembershipQueryDomainService guilds,
    ICharacterDomainService characters,
    IPartyHellInterestDomainService interest,
    IPartyAncientGateInterestDomainService ancientGateInterest) : IDungeonClearDomainService
{
    public async ValueTask<DungeonClearChange?> TryOpenClearAsync(
        AccountId accountId,
        CharacterId characterId,
        DungeonRunId expectedRunId,
        long expectedRoomVersion,
        CancellationToken cancellationToken)
    {
        var run = runs.Find(characterId);
        if (run is null || run.RunId != expectedRunId)
            run = runs.Find(expectedRunId);
        if (run is null
            || run.RunId != expectedRunId
            || run.RoomVersion != expectedRoomVersion
            || !run.Layout.Mode.Capabilities.EndsOnBossClear
            || run.ClearOpen)
        {
            return null;
        }

        // 70 IsClearDungeon @ 0x0822D08C: a maze with clear conditions clears on them alone, in
        // whatever room the last one is met, and only once; otherwise the boss room does, unless
        // the dungeon ignores that default.
        if (run.Layout.ClearsOnConditions)
        {
            if (run.ClearedAt is not null || !settlementRules.AreClearConditionsMet(run.Layout.ClearConditions,
                    new DungeonClearConditionFacts(run.DestroyedObjectCodes,
                        run.Kills.Select(kill => kill.MonsterCode).ToArray(), run.ClearedRoomMapIds)))
                return null;
        }
        else if (run.Layout.IgnoresDefaultClear
            || !run.IsBossRoom
            || !await rooms.IsCurrentRoomClearedAsync(run, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        // The room's verified clear is the dungeon fact. Quest objectives consume that fact;
        // they cannot be a prerequisite for opening the very clear that completes them.
        var activeParticipant = run.Participant
            ?? throw new InvalidOperationException("An active run view requires one participant.");
        Dictionary<CharacterId, long>? memberships = null;
        if (run.Layout.Mode.Kind is (DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase) && run.Layout.ConsumesFatigue)
        {
            memberships = new(run.Participants.Count);
            foreach (var participant in run.Participants)
            {
                var membership = await guilds.FindMembershipAsync(participant.CharacterId, cancellationToken).ConfigureAwait(false);
                if (membership is not null)
                    memberships.Add(participant.CharacterId, membership.Member.MembershipId);
            }
        }
        var gain = await ReadHellInterestGainAsync(run, cancellationToken).ConfigureAwait(false);
        var clear = runs.TryOpenClear(activeParticipant.CharacterId, expectedRunId, expectedRoomVersion, memberships);
        if (clear is null)
            return null;
        if (gain is { } amount && interest.Add(run.PartyKey, amount) is { } value)
            clear = clear with { HellInterest = (uint)value };
        if (run.ClearedAt is null && settlementRules.AncientGateInterestGain(run.Layout, run.PartyKey.Kind, run.Participants.Count) is { } gateGain
            && ancientGateInterest.Add(run.PartyKey, gateGain) is { } gateInterest)
            clear = clear with { AncientGateInterest = (uint)gateInterest };
        return clear;
    }

    private async ValueTask<decimal?> ReadHellInterestGainAsync(DungeonRunState run, CancellationToken ct)
    {
        if (run.ClearedAt is not null
            || !settlementRules.CanEarnHellInterest(run.Layout, run.Difficulty, run.Participants.Count)
            || interest.Read(run.PartyKey) is null)
            return null;

        var levels = new List<byte>(run.Participants.Count);
        foreach (var participant in run.Participants)
        {
            var progress = await characters.Get(participant.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null)
                return null;
            levels.Add(progress.Level);
        }
        return settlementRules.HellInterestGain(run.Layout.BasisLevel, run.Difficulty, levels);
    }
}
