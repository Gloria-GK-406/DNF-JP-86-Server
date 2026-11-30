using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Parties;

public sealed class PartyMemberStatusDomainServiceTests
{
    [Fact]
    public async Task Invite_and_realtime_values_come_from_their_current_domain_sources()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var session = SelectedSessionIdentity.Create(
                new AccountId(3),
                new CharacterId(1),
                new NetworkConnectionId("Game:party-status"),
                connectionGeneration: 1,
                listenerPort: 10011);
            var result = await CharacterEntryInventoryTests.CreateLifecycleResultAsync(
                session.AccountId, session.CharacterId.Value, slotIndex: 0);
            var inventory = result.CharacterInventory with
            {
                VirtualResources = [new InventoryRuntimeValueState(1, 1, 64)],
            };
            var service = new PartyMemberStatusDomainService(
                new FixedInventory(inventory),
                new FixedFatigue(new CharacterFatigueBalance(188, 31)),
                Weakness(() => 19));

            var invitation = await service.InvitationOfAsync(
                Character(session), CancellationToken.None);

            Assert.Equal(new PartyInviteDisplayState(64, 157, 19, 0), invitation);
            Assert.Equal(19, service.CurrentWeaknessOf(session.CharacterId));
        });
    }

    [Fact]
    public async Task Invitation_and_realtime_read_recovered_weakness()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var session = SelectedSessionIdentity.Create(
                new AccountId(3),
                new CharacterId(1),
                new NetworkConnectionId("Game:party-status"),
                connectionGeneration: 1,
                listenerPort: 10011);
            var result = await CharacterEntryInventoryTests.CreateLifecycleResultAsync(
                session.AccountId, session.CharacterId.Value, slotIndex: 0);
            byte weakness = 10;
            var service = new PartyMemberStatusDomainService(
                new FixedInventory(result.CharacterInventory with { VirtualResources = [] }),
                new FixedFatigue(new CharacterFatigueBalance(0, 0)),
                Weakness(() => weakness));

            Assert.Equal(new PartyInviteDisplayState(0, 0, 10, 0),
                await service.InvitationOfAsync(Character(session), CancellationToken.None));
            Assert.Equal(10, service.CurrentWeaknessOf(session.CharacterId));
            weakness = 100;
            Assert.Equal(new PartyInviteDisplayState(0, 0, 100, 0),
                await service.InvitationOfAsync(Character(session), CancellationToken.None));
            Assert.Equal(100, service.CurrentWeaknessOf(session.CharacterId));
        });
    }

    private static IWeaknessDomainService Weakness(Func<byte> value) =>
        TestRequired.Absent<IWeaknessDomainService>((method, _) => method.Name == nameof(IWeaknessDomainService.For)
            ? TestRequired.Absent<IWeakness>((member, _) => member.Name == "get_Value" ? value() : null) : null);

    private static PartyCharacterSnapshot Character(SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId, null);

    private sealed class FixedInventory(CharacterInventoryEntryState state)
        : ICharacterInventoryEntryDomainService
    {
        public ValueTask<CharacterInventoryEntryState> ReadCurrentAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => LoadAsync(accountId, characterId, cancellationToken);
        public ValueTask<CharacterInventoryEntryState> LoadAsync(
            AccountId accountId,
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(state);
    }

    private sealed class FixedFatigue(CharacterFatigueBalance balance)
        : ICharacterFatigueDomainService
    {
        public ValueTask<CharacterFatigueBalance> BalanceOfAsync(
            CharacterId characterId,
            CancellationToken cancellationToken) => ValueTask.FromResult(balance);

        public ValueTask SpendAsync(
            CharacterId characterId,
            ushort points,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask RefundAsync(
            CharacterId characterId,
            ushort points,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
