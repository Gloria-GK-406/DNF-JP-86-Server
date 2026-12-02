using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.CareerChange;

internal static class CareerChangeRegistration
{
    internal static void AddCareerChangeSlice(this IServiceCollection services)
    {
        const ClientMessageType book = ClientMessageType.GameCareerChangeBook;
        const ClientMessageType paid = ClientMessageType.GamePaidCareerChange;
        services.AddGameCmdMessageDecoder<CareerChangeBookDecoder>(book);
        services.AddGameCmdMessageDecoder<PaidCareerChangeDecoder>(paid);
        services.AddGameCmdMessageEncoder<CareerChangeReply, CareerChangeReplyEncoder>();
        services.AddGameNotiMessageEncoder<CharacterManageInfoMessage, CharacterManageInfoEncoder>();
        services.AddSessionEntryParticipant<CareerChangeEntryParticipant>();
        services.AddProtocolCommandHandler<GameCareerChangeCommand, CareerChangeResult, GameCareerChangeCommandHandler>(
            new ProtocolCommandMessageBinding(book, typeof(CareerChangeBookRequest)),
            new ProtocolCommandMessageBinding(paid, typeof(PaidCareerChangeRequest)));
        services.RegisterProtocolMessageHandler<CareerChangeMessageHandler, ICareerChangeRequest, GameCareerChangeCommand>(
            book, typeof(CareerChangeBookRequest));
        services.RegisterProtocolMessageHandler<CareerChangeMessageHandler, ICareerChangeRequest, GameCareerChangeCommand>(
            paid, typeof(PaidCareerChangeRequest));
    }
}
