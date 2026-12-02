using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

/// <summary>What the UnitedFriend slice registers; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class UnitedFriendRegistration
{
    internal static IServiceCollection AddUnitedFriendSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<AddFriendDecoder>(ClientMessageType.GameAddFriend);
        services.AddGameCmdMessageDecoder<DeleteFriendDecoder>(ClientMessageType.GameDeleteFriend);
        services.AddGameCmdMessageDecoder<UserChannelDecoder>(ClientMessageType.GameRequestUserChannel);
        services.AddGameCmdMessageDecoder<RecentPartnerListDecoder>(ClientMessageType.GameRecentPartnerList);
        services.AddGameCmdMessageEncoder<AddFriendResponse, AddFriendResponseEncoder>();
        services.AddGameCmdMessageEncoder<DeleteFriendResponse, DeleteFriendResponseEncoder>();
        services.AddGameCmdMessageEncoder<UserChannelResponse, UserChannelResponseEncoder>();
        services.AddGameCmdMessageEncoder<RecentPartnerListResponse, RecentPartnerListEncoder>();
        // The friend frames live at the Game layer because selection and the observer pushes send
        // them too; their one encoder registration each is here, and serves every sender.
        services.AddGameNotiMessageEncoder<FriendListMessage, FriendListEncoder>();
        services.AddGameNotiMessageEncoder<FriendRemovedMessage, FriendRemovedEncoder>();
        services.AddGameNotiMessageEncoder<FriendPresenceMessage, FriendPresenceEncoder>();
        // The pushes to a character's observers (Spec RQ-050 – RQ-053); they are raised from character
        // selection, the three cleanup deliveries, character deletion and the subscriptions below.
        services.AddNotificationHandler<FriendCameOnline, FriendCameOnlineHandler>();
        services.AddSessionEntryParticipant<RelationPresenceEntryParticipant>();
        services.AddSessionEntryParticipant<FriendListEntryParticipant>();
        services.AddNotificationHandler<FriendWentOffline, FriendWentOfflineHandler>();
        services.AddSessionDepartureNoticeProjection<Dfo.Server.Abstractions.Relations.FriendDepartureNotice, FriendDepartureNoticeProjection>();
        services.AddSessionDepartureNoticeProjection<Dfo.Server.Abstractions.Relations.RecentPartnerDepartureNotice, RecentPartnerDepartureNoticeProjection>();
        services.AddNotificationHandler<FriendListChanged, FriendListChangedHandler>();
        services.AddNotificationHandler<FriendRemoved, FriendRemovedHandler>();
        services.AddDomainSubscriber<CharacterLevelChanged, FriendObserverRefreshSubscriber>("friend.level-refresh",
            DomainEventDeliveryPolicy.LiveOnly, change => FriendObserverRefreshSubscriber.KeyOf(change.CharacterId));
        services.AddDomainSubscriber<CharacterGrowTypeChanged, FriendObserverRefreshSubscriber>("friend.grow-type-refresh",
            DomainEventDeliveryPolicy.LiveOnly, change => FriendObserverRefreshSubscriber.KeyOf(change.CharacterId));
        services.AddProtocolCommandHandler<GameAddFriendCommand, AddFriendResult, GameAddFriendCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameAddFriend, typeof(AddFriendRequest)));
        services.AddProtocolCommandHandler<GameDeleteFriendCommand, bool, GameDeleteFriendCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameDeleteFriend, typeof(DeleteFriendRequest)));
        services.AddProtocolCommandHandler<GameRequestUserChannelCommand, UserChannelOutcome, GameRequestUserChannelCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameRequestUserChannel, typeof(UserChannelRequest)));
        services.AddProtocolCommandHandler<GameRecentPartnerListCommand, bool, GameRecentPartnerListCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameRecentPartnerList, typeof(RecentPartnerListRequest)));
        services.RegisterProtocolMessageHandler<AddFriendHandler, AddFriendRequest, GameAddFriendCommand>(ClientMessageType.GameAddFriend);
        services.RegisterProtocolMessageHandler<DeleteFriendHandler, DeleteFriendRequest, GameDeleteFriendCommand>(ClientMessageType.GameDeleteFriend);
        services.RegisterProtocolMessageHandler<UserChannelHandler, UserChannelRequest, GameRequestUserChannelCommand>(ClientMessageType.GameRequestUserChannel);
        services.RegisterProtocolMessageHandler<RecentPartnerListHandler, RecentPartnerListRequest, GameRecentPartnerListCommand>(ClientMessageType.GameRecentPartnerList);
        return services;
    }
}
