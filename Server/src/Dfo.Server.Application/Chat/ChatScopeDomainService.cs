using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.Chat;

/// <summary>Asks each group's own owner who is in it, and keeps only those in the world.</summary>
/// <remarks>
/// Every answer is read at the moment of asking and nothing is kept, so there is no chat-side
/// member list to drift from the sessions, areas and parties it would copy. A scope that reaches
/// no one is an empty answer, not a failure: the speaker is told nothing either way.
/// </remarks>
internal sealed class ChatScopeDomainService(
    ISelectedSessionSnapshotQuery online,
    ISelectedSessionDomainService sessions,
    ITownAreaDomainService townAreas,
    ISameChannelDomainService channels,
    IPartyService parties,
    IChatConversationDomainService conversations,
    IGuildDomainStore guilds) : IChatScopeDomainService
{
    public async ValueTask<IReadOnlyList<CharacterId>> MembersOfAsync(ChatScope scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope switch
        {
            ChatScope.AreaOf area => AreaOf(area.Anchor),
            ChatScope.PartyOf party => PartyOf(party.Anchor),
            ChatScope.ChannelOf channel => ChannelOf(channel.Anchor),
            ChatScope.GuildOf guild => await GuildOfAsync(guild.Anchor, ct).ConfigureAwait(false),
            ChatScope.Server => InWorld(_ => true),
            ChatScope.Character character => sessions.TryGetInWorld(character.Target, out _) ? [character.Target] : [],
            ChatScope.Conversation conversation => ConversationOf(conversation.Id),
            _ => throw new NotSupportedException($"Chat scope '{scope.GetType().Name}' has no member rule."),
        };
    }

    private async ValueTask<CharacterId[]> GuildOfAsync(CharacterId anchor, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(anchor, out _))
            return [];
        var roster = await guilds.ReadRosterCharacterIdsAsync(anchor, ct).ConfigureAwait(false);
        return [.. roster.Where(member => sessions.TryGetInWorld(member, out _))];
    }

    private CharacterId[] AreaOf(CharacterId anchor)
    {
        // The area record is per session; one left behind by an earlier session of the anchor is not where it stands.
        if (townAreas.Find(anchor) is not { } standing || !IsCurrent(standing)
            || townAreas.Find(standing.Area) is not { } area)
            return [];
        return [.. area.Members.Where(IsCurrent).Select(member => member.CharacterId)];
    }

    private CharacterId[] PartyOf(CharacterId anchor)
    {
        var key = parties.KeyOf(anchor);
        if (key.Kind != PartyKeyKind.Real || parties.FindByKey(key) is not { } party)
            return [];
        return [.. party.Members.OrderBy(member => member.Slot)
            .Where(member => sessions.TryGetInWorld(member.CharacterId, out _))
            .Select(member => member.CharacterId)];
    }

    // Everyone on the channel the anchor entered on, wherever they stand.
    private CharacterId[] ChannelOf(CharacterId anchor) =>
        sessions.TryGetInWorld(anchor, out var session)
            ? InWorld(other => channels.AreOnSameChannel(session, other))
            : [];

    // A member counts only from the session it opened the window on; a later one has no such window.
    private CharacterId[] ConversationOf(Dfo.Server.Data.Chat.ChatConversationId id) =>
        conversations.Find(id) is not { } conversation ? []
            : [.. new[] { conversation.First, conversation.Second }
                .Where(member => sessions.TryGetInWorld(member.CharacterId, out var session) && session == member.Session)
                .Select(member => member.CharacterId)];

    private CharacterId[] InWorld(Func<Dfo.Server.Data.World.SelectedSessionIdentity, bool> belongs) =>
        [.. online.Snapshot().Where(session => belongs(session) && sessions.IsInWorld(session)).Select(session => session.CharacterId)];

    private bool IsCurrent(TownAreaMember member) =>
        sessions.TryGetInWorld(member.CharacterId, out var session) && member.Session == session;
}
