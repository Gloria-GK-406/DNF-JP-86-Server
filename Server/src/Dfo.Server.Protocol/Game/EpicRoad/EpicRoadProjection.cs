using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EpicRoad;

internal sealed record EpicRoadRemainingMessage(byte Remaining) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049A;

    internal override byte[] EncodeBody()
    {
        var body = new byte[5];
        BinaryPrimitives.WriteUInt32LittleEndian(body, IEpicRoadDomainService.DungeonId);
        body[4] = Remaining;
        return body;
    }
}

internal sealed class EpicRoadClientParticipant(IEpicRoadAccessDomainService epicRoad) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken cancellationToken)
    {
        if (context is ManagedEventClientContext.Refresh refresh
            && refresh.Reason is not EventRefreshReason.ManagedEventChanged { EventId: IEpicRoadDomainService.EventId })
            return [];
        var remaining = await epicRoad.RemainingAsync(context.Session.AccountId, context.At, cancellationToken)
            .ConfigureAwait(false);
        if (remaining is null && context.Moment != ManagedEventClientMoment.Refresh)
            return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
        };
        return [new(anchor, [new EpicRoadRemainingMessage(remaining ?? 0)])];
    }
}

internal static class EpicRoadRegistration
{
    internal static void AddEpicRoadSlice(IServiceCollection services)
    {
        services.AddGameNotiMessageEncoder<EpicRoadRemainingMessage, GameNotiStateSynchronizationEncoder<EpicRoadRemainingMessage>>();
        services.AddManagedEventClientParticipant<EpicRoadClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 60),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 60),
            new(ManagedEventClientAnchor.AfterTownReturn, 60));
    }
}
