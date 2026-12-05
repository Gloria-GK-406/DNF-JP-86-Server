using Dfo.Server.Abstractions.Notifications;

namespace Dfo.Server.Protocol.Game;

internal sealed record TownAreaEntered(byte TownId, byte AreaId, DateTimeOffset At) : INotification<TownAreaEntered>;
