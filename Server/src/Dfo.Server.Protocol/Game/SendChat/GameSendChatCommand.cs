using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Chat;
using Dfo.Server.Data.Game;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GuildAttendance;
using Dfo.Server.Protocol.Game.HugePumpkin;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.FatigueReward;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.SendChat;

public sealed record GameSendChatCommand(NetworkDispatchContext Dispatch, SendChatRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

/// <summary>The one entry every chat line takes: wire mode to scope, scope to recipients, one line to each.</summary>
/// <remarks>
/// A line that went through, or that reached no one, is not answered: the A21 client does not wait
/// for an answer to a chat line. Nor does it show its own line when sending, so every scope but a
/// whisper includes the speaker. A whisper reaches only its target, as on the 70 server.
/// <para>
/// A line in a 1:1 conversation window is the exception on both counts: the client writes it into
/// its own window as it sends it, so it goes only to the other member, and it is never refused --
/// a refusal would raise an error box over a line the window already shows.
/// </para>
/// <para>
/// A recipient who has blacklisted the speaker is left out of every scope, after the megaphone is
/// used: what the speaker paid for and sees does not depend on who has blacklisted them. A whisper
/// whose target has is therefore as silent as one to an offline name. The speaker's own blacklist
/// holds nothing back -- a blacklist only filters what its owner receives.
/// </para>
/// </remarks>
internal sealed partial class GameSendChatCommandHandler(
    ISelectedSessionDomainService sessions,
    IChatScopeDomainService scopes,
    IChatConversationDomainService conversations,
    IPublicUpgradeRoomDomainService publicUpgrade,
    IChatItemLinkDomainService itemLinks,
    ICharacterDomainService characters,
    IMailboxQueryDomainService directory,
    IChannelEntryDomainService channels,
    IMaterialConsumptionDomainService materials,
    ICharacterRelationQueryDomainService relations,
    ICommandWorkUnits units,
    ICommandProjections projections,
    IGameCommandOutbox outbox,
    IFatigueRewardDomainService fatigueReward,
    IGuildContributionDomainService contributions,
    ILuckyBalloonDomainService balloons,
    IHugePumpkinDomainService pumpkin,
    IHotDealDomainService hotDeals,
    ISeriaDecorationDomainService decoration,
    DungeonEntryCoordinator dungeonEntry,
    IYundyRunDomainService yundyRun,
    IPhantomAnvilDomainService anvil,
    ISlotMachineDomainService slotMachine,
    IFishingDomainService fishing,
    IFarmDomainService farm,
    IBingoDomainService bingo,
    IBingoNativeDomainService nativeBingo,
    IDiceBoardDomainService diceBoard,
    TimeProvider clock,
    IPhoenixWeaponDomainService phoenixWeapons,
    ILogger<GameSendChatCommandHandler> logger) : ICommandHandler<GameSendChatCommand, bool>,
    ICommandHandler<GameItemLinkChatCommand, bool>
{
    private readonly GuildDailyContributionDelivery guildDailyContribution = new(contributions, units, sessions, outbox, clock, logger);
    private readonly PhoenixWeaponChatEntry phoenixWeapon = new(phoenixWeapons, units, outbox, clock);
    private readonly PhantomAnvilChat phantomAnvil = new(anvil, units, outbox, clock);
    private readonly SlotMachineChat slotChat = new(slotMachine, units, outbox);
    private readonly FarmChat farmChat = new(farm, units, outbox, clock);
    private readonly BingoChat bingoChat = new(bingo, nativeBingo, units, outbox, clock);
    private readonly DiceBoardChat diceBoardChat = new(diceBoard, units, outbox);

    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSendChatCommand command, CancellationToken ct)
    {
        if (ChatWireModes.Route(command.Input.Mode)?.Kind == ChatKind.Area)
        {
            var text = command.Input.Text.AsSpan();
            if (text.SequenceEqual("!yundyrun"u8))
                return dungeonEntry.EnterYundyRunFromTownAsync(execution, command.Dispatch, command.Input.Metadata, ct);
            var prefix = "!yundyrun exchange "u8;
            if (text.Length == prefix.Length + 1 && text.StartsWith(prefix) && text[^1] is >= (byte)'1' and <= (byte)'5')
                return ExchangeYundyRunRewardAsync(execution, command, text[^1] - '0', ct);
        }
        return PostAsync(execution, command.Dispatch, command.Input, null, ct);
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameItemLinkChatCommand command, CancellationToken ct)
    {
        if (command.Input.Chat is { } chat)
            return await PostAsync(execution, command.Dispatch, chat, command.Input.Links, ct).ConfigureAwait(false);
        if (sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is { } speaker && sessions.IsInWorld(speaker))
            await RefuseAsync(speaker, null, true, "MalformedLink", ct).ConfigureAwait(false);
        return false;
    }

    private async ValueTask<bool> PostAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        SendChatRequest request, IReadOnlyList<ChatItemLinkKey>? links, CancellationToken ct)
    {
        var connection = dispatch.Connection;
        var isItemLink = links is not null;
        if (sessions.FindByConnection(connection.ConnectionId) is not { } speaker || !sessions.IsInWorld(speaker))
            return false;
        if (ChatWireModes.Route(request.Mode) is not { } route)
            return await RefuseAsync(speaker, request, isItemLink, "UnsupportedMode", ct).ConfigureAwait(false);
        if (isItemLink && (route.Kind is ChatKind.Conversation or ChatKind.PublicUpgrade || request.TargetServerGroup > GameProtocol.ServerIndex))
            return await RefuseAsync(speaker, request, true, "UnsupportedLinkRoute", ct).ConfigureAwait(false);
        // Refused rather than cut: a cut line is not what the player wrote.
        if (request.Text.Length == 0 || request.Text.Length > route.TextLimit)
            return await DeclineAsync(speaker, route, request, isItemLink, "TextLength", ct).ConfigureAwait(false);
        if (!ChatPreSendChecks.Passes(speaker))
            return await DeclineAsync(speaker, route, request, isItemLink, "PreSendCheck", ct).ConfigureAwait(false);
        if (!isItemLink && route.Kind == ChatKind.Area && HugePumpkinCommandFlow.ChatAction(request.Text) is { } pumpkinAction)
            return await HugePumpkinCommandFlow.RunAsync(execution, new(speaker, connection, request.Metadata), pumpkinAction,
                native: false, pumpkin, units, outbox, clock.GetUtcNow(), ct);
        ChatConversationId? conversation = null;
        if (route.Kind == ChatKind.Conversation)
        {
            conversation = new ChatConversationId(request.Aux);
            if (conversations.Find(conversation.Value)?.MemberFor(speaker) is null)
                return await DeclineAsync(speaker, route, request, isItemLink, "NotInConversation", ct).ConfigureAwait(false);
        }

        var recipient = new SelectedSessionRecipient(speaker, connection, request.Metadata);
        if (!isItemLink && route.Kind == ChatKind.Area && FishingChat.TryParse(request.Text) is { } fishingInput)
        {
            if (GameRequestFreshness.IsStale(request.Metadata)) return false;
            var result = await units.WriteAsync(execution, new("Fishing", [recipient]), async (unit, token) =>
            {
                try
                {
                    return await fishing.PlayAsync(speaker, fishingInput.Action, fishingInput.Tier, clock.GetUtcNow(), token)
                        .ConfigureAwait(false);
                }
                catch (ContainerAdditionException ex) when (ex.Reason == ContainerAdditionFailure.NoRoom)
                {
                    unit.RequireRollback();
                    return new FishingResult("背包空间不足，未扣除鱼饵或鱼获。");
                }
            }, ct).ConfigureAwait(false);
            if (sessions.IsInWorld(speaker))
                await outbox.RegisterExplicitAsync(connection.ConnectionId,
                    new(FishingChat.Replies(result, clock.GetUtcNow()), []), ct)
                    .ConfigureAwait(false);
            return true;
        }
        if (route.Kind == ChatKind.PublicUpgrade)
        {
            if (publicUpgrade.Find(speaker) is not { } room || request.Aux != room.Id || !publicUpgrade.IsHere(room.Host)
                || !room.Spectators.Prepend(room.Host).Any(member => member.Session == speaker && publicUpgrade.IsHere(member)))
                return await DeclineAsync(speaker, route, request, false, "NotInPublicUpgrade", ct).ConfigureAwait(false);
            var blockers = await units.ReadOnlyAsync(execution, new("ChatBlockers", [recipient]),
                token => BlockersAsync(speaker, token), ct).ConfigureAwait(false);
            var line = new ChatLineMessage(request.Mode, speaker.WireUserId, request.Text);
            foreach (var member in room.Spectators.Prepend(room.Host))
                if (publicUpgrade.IsHere(member) && !blockers.Contains(member.CharacterId))
                    await outbox.RegisterSessionNotiAsync(member.Session, line, ct).ConfigureAwait(false);
            return true;
        }
        if (!isItemLink && route.Kind == ChatKind.Area
            && LuckyBalloonPlayerProjection.TryParseChat(request.Text, out var action, out var openWindow))
            return await PlayLuckyBalloonAsync(execution, recipient, request.Metadata, action, openWindow, ct).ConfigureAwait(false);

        if (!isItemLink && route.Kind == ChatKind.Area && hotDeals.Enabled && IsHotDealLine(request.Text))
            return await HandleHotDealAsync(execution, recipient, request, ct).ConfigureAwait(false);
        if (!isItemLink && route.Kind == ChatKind.Area && IsSeriaDecorationLine(request.Text))
            return await HandleSeriaDecorationAsync(execution, recipient, request.Text, ct).ConfigureAwait(false);
        if (!isItemLink && route.Kind == ChatKind.Area
            && await phoenixWeapon.TryHandleAsync(execution, recipient, request.Text, ct).ConfigureAwait(false))
            return true;

        if (!isItemLink && route.Kind == ChatKind.Area && phantomAnvil.Handles(request))
        {
            await phantomAnvil.HandleAsync(execution, recipient, request.Text, ct).ConfigureAwait(false);
            return true;
        }
        if (!isItemLink && route.Kind == ChatKind.Area
            && await slotChat.TryHandleAsync(execution, recipient, request, ct).ConfigureAwait(false))
            return true;
        if (!isItemLink && route.Kind == ChatKind.Area
            && await farmChat.TryHandleAsync(execution, recipient, request, ct).ConfigureAwait(false))
            return true;

        if (!isItemLink && route.Kind == ChatKind.Area
            && await bingoChat.TryHandleAsync(execution, recipient, request, ct).ConfigureAwait(false))
            return true;

        if (!isItemLink && route.Kind == ChatKind.Area
            && await FatigueRewardPlayerAction.TryHandleChatAsync(execution, recipient, request.Text, fatigueReward,
                units, outbox, clock, ct).ConfigureAwait(false))
            return true;
        if (!isItemLink && route.Kind == ChatKind.Area
            && await diceBoardChat.TryHandleAsync(execution, recipient, request, ct).ConfigureAwait(false))
            return true;

        IReadOnlyList<ChatItemDisplay>? items = null;
        if (links is not null)
        {
            // Resolving the current container enlists the transaction's binding guard.
            items = await units.WriteAsync(execution, new("ChatItemLinks", [recipient]),
                (_, token) => itemLinks.ReadAsync(speaker.CharacterId, links, token), ct).ConfigureAwait(false);
            if (items.Count == 0 || ItemLinkChatPayload.ProjectText(request.Text, items, route.TextLimit) is not { } text)
                return await RefuseAsync(speaker, request, true, "InvalidItemLink", ct).ConfigureAwait(false);
            request = request with { Text = text };
        }
        var facts = route.NameLimit is null ? new ChatFacts(null, null, null, null)
            : await units.ReadOnlyAsync(execution, new("ChatParticipants", [recipient]),
                token => ReadFactsAsync(speaker, route, request, token), ct).ConfigureAwait(false);
        if (route.NameLimit is { } nameLimit && (facts.SpeakerName is not { Length: > 0 } name || name.Length > nameLimit))
            return await DeclineAsync(speaker, route, request, isItemLink, "SpeakerName", ct).ConfigureAwait(false);

        byte channelId = 0;
        if (route.MegaphoneItemId is not null)
        {
            var channel = await channels.ResolveAsync(speaker.ListenerPort, ct).ConfigureAwait(false);
            if (channel.ChannelId is < 0 or > byte.MaxValue)
                return await RefuseAsync(speaker, request, isItemLink, "ChannelId", ct).ConfigureAwait(false);
            channelId = (byte)channel.ChannelId;
        }

        IReadOnlyList<IGameServerMessage> followUp = [];
        if (route.MegaphoneItemId is { } itemId)
        {
            if (MegaphoneSlot(request.Aux) is not { } slot)
                return await RefuseAsync(speaker, request, isItemLink, "UnmappedSlot", ct).ConfigureAwait(false);
            var consumed = await units.WriteAsync(execution, new("ChatMegaphone", [recipient]),
                (_, token) => materials.ConsumeAsync(speaker, [new MaterialCost(slot, itemId, 1)], token), ct).ConfigureAwait(false);
            if (!consumed.Success)
                return await RefuseAsync(speaker, request, isItemLink, consumed.Rejection!, ct).ConfigureAwait(false);
            followUp = [SlotState(consumed.Debits.Single(), clock.GetUtcNow())];
        }

        var members = facts.GuildMembers ?? (Scope(speaker, route.Kind, facts.Target, conversation) is { } scope
            ? await scopes.MembersOfAsync(scope, ct).ConfigureAwait(false) : []);
        if (route.Kind is ChatKind.Whisper or ChatKind.Conversation)
            members = [.. members.Where(member => member != speaker.CharacterId)];
        if (members.Count != 0)
        {
            // Routes that already read facts read the blockers with them; the rest read them only when
            // someone is there to filter, so neither pays for a second transaction.
            var blockers = facts.Blockers ?? await units.ReadOnlyAsync(execution, new("ChatBlockers", [recipient]),
                token => BlockersAsync(speaker, token), ct).ConfigureAwait(false);
            if (blockers.Count != 0)
                members = [.. members.Where(member => !blockers.Contains(member))];
        }
        if (members.Count != 0)
        {
            var line = Line(speaker, route.Kind, request, facts.SpeakerName, channelId, conversation);
            if (items is not null) line = WithItems(line, items);
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters(members),
                new ChatMessagePosted(line, speaker.CharacterId, followUp), ct)
                .ConfigureAwait(false);
        }
        else if (followUp.Count != 0)
            await outbox.RegisterExplicitAsync(connection.ConnectionId, new(followUp, []), ct).ConfigureAwait(false);
        if (route.Kind == ChatKind.Guild && members.Count != 0)
            await guildDailyContribution.AwardAsync(execution, speaker, GuildDailyContributionKind.Chat, ct).ConfigureAwait(false);
        logger.LogDebug("Chat character={Character} mode={Mode} kind={Kind} recipients={Recipients}",
            speaker.CharacterId, request.Mode, route.Kind, members.Count);
        return true;
    }

    private async ValueTask<bool> PlayLuckyBalloonAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        GameMessageMetadata metadata, LuckyBalloonAction action, bool openWindow, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        var stale = action.Kind != LuckyBalloonActionKind.Status && GameRequestFreshness.IsStale(metadata);
        if (action.Kind == LuckyBalloonActionKind.OpenBox)
        {
            if (stale) return false;
            var opened = await units.WriteAsync<(bool Opened, GameExplicitMessageDelivery? Delivery)>(
                execution, new("LuckyBalloonOpenBox", [recipient], Footprint: CommandFootprintMode.NonRequest), async (unit, token) =>
            {
                var result = await balloons.OpenCarriedBoxAsync(recipient.Session, unit.Footprint, token).ConfigureAwait(false);
                if (result is not { LuckyBalloon: { } box, OpeningReceipt: { } receipt }) return (false, null);
                return (true, new([.. GameInventoryDelivery.Notifications(receipt), new LuckyBalloon.LuckyBalloonBoardMessage(box.State)], []));
            }, ct).ConfigureAwait(false);
            await outbox.RegisterSessionExplicitAsync(recipient.Session, opened.Delivery ??
                new([new GameServerNoticeMessage("[8周年幸运气球] 无可用礼盒，或活动、地点及每日开盒上限不允许使用。", GameServerNoticeModes.ChatLine)], []), ct)
                .ConfigureAwait(false);
            return opened.Opened;
        }
        LuckyBalloonResult result;
        if (action.Kind == LuckyBalloonActionKind.Status)
            result = await units.WriteAsync(execution, new("LuckyBalloonStatus", [recipient], Footprint: CommandFootprintMode.None),
                (_, token) => balloons.PlayAsync(recipient.Session, action, at, null, token), ct).ConfigureAwait(false);
        else if (stale)
            result = new(LuckyBalloonOutcome.Duplicate);
        else
            result = await units.WriteAsync(execution, new("LuckyBalloonPlay", [recipient], Footprint: CommandFootprintMode.NonRequest),
                (unit, token) => balloons.PlayAsync(recipient.Session, action, at, unit.Footprint, token), ct).ConfigureAwait(false);
        await outbox.RegisterSessionExplicitAsync(recipient.Session, LuckyBalloonPlayerProjection.Compose(result, openWindow: openWindow), ct)
            .ConfigureAwait(false);
        return LuckyBalloonPlayerProjection.Succeeded(result);
    }

    private async ValueTask<ChatFacts> ReadFactsAsync(SelectedSessionIdentity speaker, ChatRoute route,
        SendChatRequest request, CancellationToken ct)
    {
        var name = route.NameLimit is null ? null
            : (await characters.Get(speaker.CharacterId).IdentityAsync(ct).ConfigureAwait(false))?.Name;
        CharacterId? target = null;
        if (route.Kind == ChatKind.Whisper && request.TargetName is { Length: > 0 } targetName)
            target = (await directory.FindRecipientAsync(targetName, ct).ConfigureAwait(false))?.CharacterId;
        var guildMembers = route.Kind == ChatKind.Guild
            ? await scopes.MembersOfAsync(new ChatScope.GuildOf(speaker.CharacterId), ct).ConfigureAwait(false)
            : null;
        return new ChatFacts(name, target, await BlockersAsync(speaker, ct).ConfigureAwait(false), guildMembers);
    }

    private async ValueTask<IReadOnlySet<CharacterId>> BlockersAsync(SelectedSessionIdentity speaker, CancellationToken ct) =>
        (await relations.ObserversOfAsync(speaker.CharacterId, CharacterRelationKind.Blacklist, ct).ConfigureAwait(false)).ToHashSet();

    // A whisper to no one by that name, or to someone offline, is silent: the speaker is told nothing.
    private static ChatScope? Scope(SelectedSessionIdentity speaker, ChatKind kind, CharacterId? target,
        ChatConversationId? conversation) => kind switch
    {
        ChatKind.Area => new ChatScope.AreaOf(speaker.CharacterId),
        ChatKind.Party => new ChatScope.PartyOf(speaker.CharacterId),
        ChatKind.Guild => null, // Read with the guild member and blacklist facts in the same work unit.
        ChatKind.ChannelMegaphone => new ChatScope.ChannelOf(speaker.CharacterId),
        ChatKind.ServerMegaphone => new ChatScope.Server(),
        ChatKind.Whisper => target is { } character ? new ChatScope.Character(character) : null,
        ChatKind.Conversation => new ChatScope.Conversation(conversation!.Value),
        _ => throw new NotSupportedException($"Chat kind '{kind}' has no scope."),
    };

    private static IGameNotiMessage Line(SelectedSessionIdentity speaker, ChatKind kind, SendChatRequest request,
        byte[]? name, byte channelId, ChatConversationId? conversation) => kind switch
    {
        ChatKind.Area or ChatKind.Party => new ChatLineMessage(request.Mode, speaker.WireUserId, request.Text),
        ChatKind.Whisper or ChatKind.Guild => new WhisperMessage(request.Mode, name!, request.Text),
        ChatKind.ChannelMegaphone or ChatKind.ServerMegaphone => new MegaphoneMessage(request.Mode, GameProtocol.ServerIndex,
            channelId, speaker.WireUserId, name!, request.Text),
        ChatKind.Conversation => new ConversationMessage(conversation!.Value, name!, request.Text),
        _ => throw new NotSupportedException($"Chat kind '{kind}' has no frame."),
    };

    private static IGameNotiMessage WithItems(IGameNotiMessage line, IReadOnlyList<ChatItemDisplay> items) => line switch
    {
        ChatLineMessage local => new ItemLinkChatLine(local, items),
        WhisperMessage named => new NamedItemLinkChatLine(named, items),
        MegaphoneMessage megaphone => new ItemLinkMegaphone(megaphone, items),
        _ => throw new NotSupportedException($"Chat message '{line.MessageType}' has no item-link frame."),
    };

    private static BusinessSlot? MegaphoneSlot(uint aux)
    {
        if (aux > ushort.MaxValue) return null;
        try { return A21InventoryLayout.ToBusinessSlot(new GameSlot(InventoryContainerType.Main, checked((int)aux))); }
        catch (InventorySlotMappingException) { return null; }
    }

    private static IGameServerMessage SlotState(MaterialDebit debit, DateTimeOffset at)
    {
        var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
        return debit.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space,
                [new InventoryItemState(null, slot.Index, remaining)], at))
            : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at);
    }

    // A conversation line that cannot go is dropped without a word: see the class remarks.
    private async ValueTask<bool> DeclineAsync(SelectedSessionIdentity speaker, ChatRoute route, SendChatRequest request,
        bool isItemLink, string reason, CancellationToken ct)
    {
        if (route.Kind != ChatKind.Conversation)
            return await RefuseAsync(speaker, request, isItemLink, reason, ct).ConfigureAwait(false);
        logger.LogInformation("Conversation line dropped character={Character} conversation={Conversation} bytes={Bytes} reason={Reason}",
            speaker.CharacterId, request.Aux, request.Text.Length, reason);
        return false;
    }

    private async ValueTask<bool> RefuseAsync(SelectedSessionIdentity speaker, SendChatRequest? request,
        bool isItemLink, string reason, CancellationToken ct)
    {
        logger.LogInformation("Chat refused character={Character} mode={Mode} bytes={Bytes} reason={Reason}",
            speaker.CharacterId, request?.Mode, request?.Text.Length, reason);
        IGameCmdMessage refusal = isItemLink ? new ItemLinkChatRefusal() : new SendChatRefusal();
        await outbox.RegisterCmdAsync(speaker.ConnectionId, refusal, ct).ConfigureAwait(false);
        return false;
    }

    /// <param name="Blockers">Who has blacklisted the speaker; null when no facts were read.</param>
    private sealed record ChatFacts(byte[]? SpeakerName, CharacterId? Target, IReadOnlySet<CharacterId>? Blockers,
        IReadOnlyList<CharacterId>? GuildMembers);
}

public sealed record GameItemLinkChatCommand(NetworkDispatchContext Dispatch, ItemLinkChatRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class SendChatHandler(ICommandBus commands) : ClientMessageHandler<SendChatRequest>,
    Dfo.Server.Application.Dispatching.IProtocolCommandMessageHandler<GameSendChatCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SendChatRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSendChatCommand(context, message), ct).ConfigureAwait(false);
}

public sealed class ItemLinkChatHandler(ICommandBus commands) : ClientMessageHandler<ItemLinkChatRequest>,
    Dfo.Server.Application.Dispatching.IProtocolCommandMessageHandler<GameItemLinkChatCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, ItemLinkChatRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameItemLinkChatCommand(context, message), ct).ConfigureAwait(false);
}
