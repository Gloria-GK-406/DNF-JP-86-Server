using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Abstractions.Trade;

/// <summary>A trade the leaver was in, closed unsettled by its departure; the side still in the world is told.</summary>
public sealed record PlayerTradeDepartureNotice(IPlayerTradeSession Trade) : ISessionDepartureNotice;
