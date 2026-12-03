using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;
namespace Dfo.Server.Protocol.Game.LearnSkill;
public sealed record GameChangeSkillSlotCommand(NetworkDispatchContext Dispatch, ChangeSkillSlotRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
public sealed class GameChangeSkillSlotCommandHandler(ISelectedSessionDomainService sessions,
    ICharacterSkillLearningDomainService learning, ICommandWorkUnits units, IGameCommandOutbox outbox,
    ILogger<GameChangeSkillSlotCommandHandler> logger) : ICommandHandler<GameChangeSkillSlotCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameChangeSkillSlotCommand command, CancellationToken ct)
    {
        var message = command.Input;
        var connection = command.Dispatch.Connection.ConnectionId;
        var session = sessions.FindByConnection(connection);
        var success = session is not null && await units.WriteAsync(context, new("ChangeSkillSlot", []),
            (_, token) => learning.SwapSlotsAsync(session, message.Page, message.First, message.Second, token), ct)
            .ConfigureAwait(false);
        logger.LogInformation("Skill slot swap connection={Connection} character={Character} page={Page} slots={First}/{Second} accepted={Accepted}",
            connection, session?.CharacterId.Value, message.Page, message.First, message.Second, success);
        await outbox.RegisterCmdAsync(connection, new ChangeSkillSlotResponse(success, message.Page, message.First, message.Second), ct)
            .ConfigureAwait(false);
        return true;
    }
}
