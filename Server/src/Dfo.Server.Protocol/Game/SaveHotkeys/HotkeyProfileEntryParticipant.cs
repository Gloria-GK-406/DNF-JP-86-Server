using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.SaveHotkeys;

/// <summary>Activates the selected character's hotkey profile for the connection that selected it.</summary>
/// <remarks>
/// Only while the selection request is still the current one, the selected session is neither stale nor fenced and
/// the connection still owns the selected character; anything else fails the entry.
/// </remarks>
internal sealed class HotkeyProfileEntryParticipant(IOnlineUserQueryDomainService users, ISelectedSessionDomainService sessions,
    IClientSettingsDomainService clientSettings) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Hotkeys;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var session = context.Session;
        if (!users.TryGetByConnection(session.ConnectionId, out var current) || current is null)
            throw new InvalidOperationException("Selected hotkey profile has no current connection.");
        var origin = new ClientSettingsOrigin(current.SessionIdentity, session.AccountId, current.Generation, session);
        // Job 10 is Creator in the server career catalog (70/upstream reference); A21's
        // receiver selects its Creator default resource when 1C7.keyType is 1.
        var keyType = context.Snapshot.Character.Identity.Job == 10 ? (byte)1 : (byte)0;
        context.DemandCurrent();
        if (origin.SelectedSession is { } selected)
        {
            if (sessions.StandingOf(selected) is not { Fenced: false })
                throw new InvalidOperationException("The selected session is stale or has an unknown settlement outcome.");
            if (users.TryGetByConnection(selected.ConnectionId, out var user) && user is not null
                && (user.AccountId != selected.AccountId || user.CurrentCharacterId != selected.CharacterId))
                throw new InvalidOperationException("The recipient connection no longer owns the selected character.");
        }
        if (!clientSettings.ActivateHotkeyProfile(origin, keyType))
            throw new InvalidOperationException("Selected hotkey profile identity changed during delivery.");
        return ValueTask.CompletedTask;
    }
}
