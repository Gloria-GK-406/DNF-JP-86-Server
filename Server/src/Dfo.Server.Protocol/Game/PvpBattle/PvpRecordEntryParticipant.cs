using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Protocol.Game.PvpTotalMatchTeam;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.PvpBattle;

/// <summary>The selected character's duel record and its account's total-match team, after the hotkeys.</summary>
/// <remarks>
/// NOTI <c>0x0030</c> right after HOTKEY_OPTION, as upstream <c>NewCharacterInitSequence</c> places it (after both
/// USERINFO0 and the hotkeys): without it the client's grade bar reads 0/0. Every channel gets it, a duel lobby or not.
/// Both are read inside the entry's transaction, after the writes before the snapshot.
/// </remarks>
internal sealed class PvpRecordEntryParticipant(IPvpRecordDomainService records, IPvpTotalMatchTeamDomainService teams)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchAfterHotkeys;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        var record = await records.ViewAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        var team = await teams.ReadAsync(session.AccountId, cancellationToken).ConfigureAwait(false);
        foreach (var message in Frames(record, team))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What this slot adds to the batch: the record, and the team behind it when the account has one.</summary>
    internal static IReadOnlyList<IGameServerMessage> Frames(PvpRecordView record, PvpTotalMatchTeamView? team) =>
        team is null ? [new PvpRecordMessage(record)] : [new PvpRecordMessage(record), new PvpTotalMatchTeamInfo(team)];
}
