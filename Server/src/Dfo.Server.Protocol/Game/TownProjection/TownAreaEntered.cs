using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.TownProjection;

internal sealed record TownAreaEntered(SelectedSessionIdentity Session, TownAreaKey Area) : INotification<TownAreaEntered>;
