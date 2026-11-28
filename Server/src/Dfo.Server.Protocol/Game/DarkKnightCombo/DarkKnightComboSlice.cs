using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.DarkKnightCombo;

internal sealed record SaveDarkKnightComboRequest(GameMessageMetadata Metadata, byte PageIndex,
    IReadOnlyList<DarkKnightComboSequence> Sequences) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSaveDarkKnightCombo;
}

internal sealed record ResetDarkKnightExtensionRequest(GameMessageMetadata Metadata, byte PageIndex) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameResetDarkKnightExtension;
}

internal sealed record ResetDarkKnightExtensionResponse(bool Accepted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameResetDarkKnightExtension;
}

internal sealed class SaveDarkKnightComboDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        DarkKnightComboPayloadCodec.TryReadBlock(body, allowSkippedRecords: true, out var page, out var sequences)
            ? new SaveDarkKnightComboRequest(metadata, page, sequences)
            : throw new InvalidDataException("Invalid A21 Dark Knight combo edit.");
}

internal sealed class ResetDarkKnightExtensionDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 1 && body[0] <= 1
            ? new ResetDarkKnightExtensionRequest(metadata, body[0])
            : throw new InvalidDataException("A21 Dark Knight extension reset requires one valid page byte.");
}

internal sealed class ResetDarkKnightExtensionEncoder : GameCmdMessageEncoder<ResetDarkKnightExtensionResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ResetDarkKnightExtensionResponse message) =>
        OnePayload(message, message.Accepted ? GameCmdEnvelope.Accept() : GameCmdEnvelope.Refuse(0x03));
}

internal sealed record SaveDarkKnightComboCommand(NetworkDispatchContext Dispatch, SaveDarkKnightComboRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class SaveDarkKnightComboHandler(ICommandBus commands)
    : ClientMessageHandler<SaveDarkKnightComboRequest>, IProtocolCommandMessageHandler<SaveDarkKnightComboCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, SaveDarkKnightComboRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new SaveDarkKnightComboCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class SaveDarkKnightComboCommandHandler(
    ISelectedSessionDomainService sessions, ICharacterDarkKnightComboDomainService combos,
    ICharacterDarkKnightComboEditDomainService edits, ICommandWorkUnits units)
    : ICommandHandler<SaveDarkKnightComboCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, SaveDarkKnightComboCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || input.Sequences.Count == 0
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        return await units.WriteAsync(context, new("dark-knight-combo", [new(actor, connection, input.Metadata)]),
            async (_, token) =>
            {
                var book = combos.BookOf(actor.AccountId, actor.CharacterId);
                var existing = await book.FindPageAsync(input.PageIndex, token).ConfigureAwait(false);
                IReadOnlyList<DarkKnightComboSequence> saved = [];
                if (existing is not null && !DarkKnightComboPayloadCodec.TryReadStoredBlock(existing, out saved))
                    return false;

                var merged = await edits.MergeAsync(actor, input.PageIndex, saved, input.Sequences, token)
                    .ConfigureAwait(false);
                if (merged is null || merged.Count > byte.MaxValue)
                    return false;

                var body = DarkKnightComboPayloadCodec.EncodeBlock(input.PageIndex, merged);
                if (existing is null || !body.AsSpan().SequenceEqual(existing.EncodedBody))
                    await book.SetPageAsync(new(input.PageIndex, body), token).ConfigureAwait(false);
                return true;
            }, ct).ConfigureAwait(false);
    }
}

internal sealed record ResetDarkKnightExtensionCommand(NetworkDispatchContext Dispatch, ResetDarkKnightExtensionRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class ResetDarkKnightExtensionHandler(ICommandBus commands)
    : ClientMessageHandler<ResetDarkKnightExtensionRequest>, IProtocolCommandMessageHandler<ResetDarkKnightExtensionCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, ResetDarkKnightExtensionRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new ResetDarkKnightExtensionCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class ResetDarkKnightExtensionCommandHandler(
    ISelectedSessionDomainService sessions, ICharacterDarkKnightComboEditDomainService edits,
    ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<ResetDarkKnightExtensionCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, ResetDarkKnightExtensionCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        var result = await units.WriteAsync(context,
            new("dark-knight-extension-reset", [new(actor, connection, input.Metadata)]),
            (_, token) => edits.ResetExtensionAsync(actor, input.PageIndex, token), ct).ConfigureAwait(false);
        var response = new ResetDarkKnightExtensionResponse(result.Accepted);
        IReadOnlyList<IGameServerMessage> messages = result.UpdatedSkills is { } skills
            ? [new SkillStateMessage(skills), response]
            : [response];
        await outbox.RegisterBatchAsync(connection, messages, ct).ConfigureAwait(false);
        return result.Accepted;
    }
}

internal static class DarkKnightComboRegistration
{
    internal static IServiceCollection AddDarkKnightComboSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<SaveDarkKnightComboDecoder>(ClientMessageType.GameSaveDarkKnightCombo);
        services.AddProtocolCommandHandler<SaveDarkKnightComboCommand, bool, SaveDarkKnightComboCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSaveDarkKnightCombo, typeof(SaveDarkKnightComboRequest)));
        services.RegisterProtocolMessageHandler<SaveDarkKnightComboHandler, SaveDarkKnightComboRequest, SaveDarkKnightComboCommand>(
            ClientMessageType.GameSaveDarkKnightCombo);

        services.AddGameCmdMessageDecoder<ResetDarkKnightExtensionDecoder>(ClientMessageType.GameResetDarkKnightExtension);
        services.AddGameCmdMessageEncoder<ResetDarkKnightExtensionResponse, ResetDarkKnightExtensionEncoder>();
        services.AddProtocolCommandHandler<ResetDarkKnightExtensionCommand, bool, ResetDarkKnightExtensionCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameResetDarkKnightExtension, typeof(ResetDarkKnightExtensionRequest)));
        services.RegisterProtocolMessageHandler<ResetDarkKnightExtensionHandler, ResetDarkKnightExtensionRequest, ResetDarkKnightExtensionCommand>(
            ClientMessageType.GameResetDarkKnightExtension);
        return services;
    }
}
