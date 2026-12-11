using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal sealed record PhoenixWeaponPanelMessage(PhoenixWeaponPanel? State)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x045F;

    internal override byte[] EncodeBody()
    {
        // A21 GrowSupportEvent reads one 51-byte record.
        var body = new byte[51];
        if (State is not { } state) return body;

        body[0] = state.Eligible ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), state.DailyClears);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), state.TotalClears);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(9), state.ClaimedLevels);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(13), state.ClaimedClears);
        body[17] = (byte)state.UpgradeReward;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), state.Level);
        var name = Encoding.UTF8.GetString(state.Name);
        Encoding.UTF8.GetEncoder().Convert(name.AsSpan(), body.AsSpan(22, 28), true, out _, out _, out _);
        return body;
    }
}

internal sealed class PhoenixWeaponClientParticipant(IPhoenixWeaponDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        var ownRefresh = context is ManagedEventClientContext.Refresh { Reason: var reason } && reason switch
        {
            EventRefreshReason.ManagedEventChanged change => change.EventId == PhoenixWeaponEvent.Definition.EventId,
            EventRefreshReason.EventSignal signal => signal.EventId == PhoenixWeaponEvent.Definition.EventId
                && signal.Kind == PhoenixWeaponEvent.UpgradeRewardKind,
            _ => false,
        };
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientContext.Refresh when ownRefresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null) return [];

        var state = await activity.ReadPanelAsync(context.Session, context.At, ct).ConfigureAwait(false);
        return state is not null || ownRefresh ? [new(anchor.Value, [new PhoenixWeaponPanelMessage(state)])] : [];
    }
}

internal static class PhoenixWeaponRegistration
{
    internal static void AddPhoenixWeaponSlice(this IServiceCollection services)
    {
        services.AddChatCommand<PhoenixWeaponChatEntry>();
        services.AddGameCmdMessageDecoder<PhoenixLevelRewardDecoder>(ClientMessageType.GamePhoenixLevelReward);
        services.AddGameCmdMessageEncoder<PhoenixLevelRewardAck, PhoenixLevelRewardAckEncoder>();
        services.AddGameCmdMessageDecoder<PhoenixPermanentDecoder>(ClientMessageType.GamePhoenixPermanent);
        services.AddGameCmdMessageEncoder<PhoenixPermanentAck, PhoenixPermanentAckEncoder>();
        services.AddGameCmdMessageDecoder<PhoenixRequiemDecoder>(ClientMessageType.GamePhoenixRequiemExchange);
        services.AddGameCmdMessageEncoder<PhoenixRequiemAck, PhoenixRequiemAckEncoder>();
        services.AddSessionEntryParticipant<PhoenixStarterEntryParticipant>();
        services.AddGameNotiMessageEncoder<PhoenixWeaponPanelMessage, GameNotiStateSynchronizationEncoder<PhoenixWeaponPanelMessage>>();
        services.AddManagedEventClientParticipant<PhoenixWeaponClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 65),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 65),
            new(ManagedEventClientAnchor.AfterTownReturn, 65));
        services.AddProtocolCommandHandler<PhoenixLevelRewardCommand, bool, PhoenixLevelRewardCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GamePhoenixLevelReward, typeof(PhoenixLevelRewardRequest)));
        services.RegisterProtocolMessageHandler<PhoenixLevelRewardHandler, PhoenixLevelRewardRequest, PhoenixLevelRewardCommand>(
            ClientMessageType.GamePhoenixLevelReward);
        services.AddProtocolCommandHandler<PhoenixPermanentCommand, bool, PhoenixPermanentCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GamePhoenixPermanent, typeof(PhoenixPermanentRequest)));
        services.RegisterProtocolMessageHandler<PhoenixPermanentHandler, PhoenixPermanentRequest, PhoenixPermanentCommand>(
            ClientMessageType.GamePhoenixPermanent);
        services.AddProtocolCommandHandler<PhoenixRequiemCommand, bool, PhoenixRequiemCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GamePhoenixRequiemExchange, typeof(PhoenixRequiemRequest)));
        services.RegisterProtocolMessageHandler<PhoenixRequiemHandler, PhoenixRequiemRequest, PhoenixRequiemCommand>(
            ClientMessageType.GamePhoenixRequiemExchange);
    }
}
