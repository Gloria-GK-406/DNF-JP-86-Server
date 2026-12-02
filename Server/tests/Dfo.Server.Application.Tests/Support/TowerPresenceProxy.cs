using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Tests.Support;

internal class TowerPresenceProxy : DispatchProxy
{
    /// <summary>The seated characters; seating one writes the activity store as a real tower entry would.</summary>
    public Seats Members { get; }

    public TowerPresenceProxy() => Members = new(this);

    /// <summary>Which tower the registry names for the members; a Boss tower seat is invisible to this illusion tower.</summary>
    public DungeonParticipationMode Mode { get; set; } = DungeonParticipationMode.IllusionTower;

    public static IIllusionTowerDomainService Create(out TowerPresenceProxy control)
    {
        var service = DispatchProxy.Create<IIllusionTowerDomainService, TowerPresenceProxy>();
        control = (TowerPresenceProxy)(object)service;
        return service;
    }

    /// <summary>
    /// Registers this tower and makes the occupancy registry agree with it, the way a real tower
    /// entry claims participation: its members are in a dungeon for every "in a dungeon" check.
    /// </summary>
    public void Register(Microsoft.Extensions.DependencyInjection.IServiceCollection services)
    {
        services.AddSingleton((IIllusionTowerDomainService)(object)this);
        // The seats are written into the store the composition reads, as soon as it is built: the admission reads the
        // store alone, so nothing else need resolve the registry first.
        services.AddSingleton(provider =>
        {
            var activities = ActivatorUtilities.CreateInstance<CharacterActivityStore>(provider);
            Members.Attach(activities);
            return activities;
        });
        services.AddSingleton<IDungeonParticipationDomainService>(provider =>
            new Participation(ActivatorUtilities.CreateInstance<Dfo.Server.Application.World.DungeonParticipationDomainService>(provider), this));
    }

    /// <summary>The seated characters, mirrored into the store of the composition the tower is registered in.</summary>
    /// <remarks>The tower stands in for the owner that would write the store, so it writes what that owner's entry would.</remarks>
    internal sealed class Seats(TowerPresenceProxy tower)
    {
        private readonly HashSet<CharacterId> seated = [];
        private CharacterActivityStore? store;

        public bool Contains(CharacterId character) => seated.Contains(character);

        public void Add(CharacterId character)
        {
            if (seated.Add(character)) Write(character);
        }

        internal void Attach(CharacterActivityStore activities)
        {
            store = activities;
            foreach (var character in seated) Write(character);
        }

        private void Write(CharacterId character)
        {
            if (store is not { } activities) return;
            var held = tower.Mode switch
            {
                DungeonParticipationMode.IllusionTower => CharacterActivity.IllusionTowerDungeon | CharacterActivity.IllusionTowerSeat,
                DungeonParticipationMode.BossTower => CharacterActivity.BossTowerDungeon,
                _ => CharacterActivity.OrdinaryDungeon,
            };
            TestGameplay.Run(() => activities.Hold(held, character, null, ActivityWrite.Immediate));
        }
    }

    private readonly Guid runId = Guid.NewGuid();

    private sealed class Participation(IDungeonParticipationDomainService inner, TowerPresenceProxy tower) : IDungeonParticipationDomainService
    {
        public DungeonParticipationOwner? Find(CharacterId character) => tower.Members.Contains(character)
            ? new(tower.Mode, tower.runId) : inner.Find(character);
        public bool TryClaim(IReadOnlyList<CharacterId> characters, DungeonParticipationOwner owner) => inner.TryClaim(characters, owner);
        public void Release(CharacterId character, DungeonParticipationOwner expected) => inner.Release(character, expected);
        public void ReleaseCommitted(CharacterId character, DungeonParticipationOwner expected) => inner.ReleaseCommitted(character, expected);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
    {
        nameof(IIllusionTowerDomainService.IsInTower) => Mode == DungeonParticipationMode.IllusionTower && Members.Contains((CharacterId)args![0]!),
        nameof(IIllusionTowerDomainService.Find) => null,
        _ => throw new NotSupportedException(targetMethod?.Name),
    };
}
