using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal sealed partial class ManagedEventBaselineHost
{
    public async Task<IReadOnlyList<string>> EntryAsync(bool duel = false, bool withoutSnapshot = false)
    {
        var port = duel ? DuelPort : TownPort;
        var session = SelectedSessionIdentity.Create(new(1), new(1), new("entry-baseline"), 1, port);
        var batch = await TestGameplay.RunAsync(Services, async () =>
        {
            var result = await ReadEntryAsync(port, withoutSnapshot);
            Assert.Equal(duel, result.World.Channel.SkillGroup == SkillGroup.Duel);
            return await ((SelectedCharacterEntryBody)Get<ISessionEntryBody>()).ComposeBatchAsync(result, session, default);
        });
        var frames = SessionEntrySlots.Ordered.Select(SelectedCharacterEntryBody.BatchSegment)
            .Where(segment => segment is not null)
            .SelectMany(segment => segment!(batch)).ToArray();
        return
        [
            $"batch-frames={frames.Length}",
            .. frames.SelectMany((message, position) => message is CharacterBuffAdded
                || message is GameStateSynchronizationMessage synchronization && IsEntryEventFrame(synchronization.Type)
                ? Encode(message).Select(frame => FrameLine(position, frame)) : []),
        ];
    }

    public async Task<IReadOnlyList<string>> TownReturnAsync(bool withoutSnapshot = false)
    {
        var frames = await TestGameplay.RunAsync(Services, async () =>
        {
            var result = await ReadEntryAsync(Session.ListenerPort, withoutSnapshot);
            return await Get<TownReturnProjection>().FramesAsync(Session, result, result.Character.Position, default);
        });
        return
        [
            $"batch-frames={frames.Count}",
            .. frames.SelectMany((message, position) => Encode(message).Select(frame => FrameLine(position, frame))),
        ];
    }

    private async ValueTask<SelectCharacterResult> ReadEntryAsync(int port, bool withoutSnapshot)
    {
        var at = Now;
        var channel = await Get<IChannelEntryDomainService>().ResolveAsync(port, default);
        var offers = await Get<IQuestQueryDomainService>().ReadAvailableAsync(new(1), new(1), default);
        var seed = CharacterContent.Entry(new(1), new(1), at, channel, offers);
        return withoutSnapshot ? seed : seed with
        {
            Events = await Get<IEventPlayerProjectionDomainService>().ReadAtAsync(new(1), at, default),
        };
    }

    private static bool IsEntryEventFrame(ushort type) => type is 0x006C or 0x042D or 0x049D or 0x033F
        or 0x04B8 or 0x04B9 or 0x04BA or 0x04BB or 0x0013 or 0x0015 or 0x01EB or GameProtocol.LuckyCharacterListType;

    // Character-only fixture data for the entry factory and the refresh's skill frame.
    // The entry adapter supplies Events from the registered production projection.
    private sealed class CharacterContent(TimeProvider clock, IChannelEntryDomainService channels, IEventPlayerProjectionDomainService? events)
        : ICharacterCurrentStateQueryDomainService
    {
        public static CharacterSkillProtocolMirrorState Mirror { get; } = new(270, 275, 28, 30);

        public async ValueTask<SelectCharacterResult> ReadAsync(SelectedSessionIdentity selected, CancellationToken ct)
        {
            var at = clock.GetUtcNow();
            var snapshot = Entry(selected.AccountId, selected.CharacterId, at,
                await channels.ResolveAsync(selected.ListenerPort, ct), new([]));
            return events is null ? snapshot
                : snapshot with { Events = await events.ReadAtAsync(selected.AccountId, at, ct) };
        }

        public static SelectCharacterResult Entry(AccountId account, CharacterId character, DateTimeOffset at,
            ChannelEntryIdentity channel, AvailableQuestEntryState offers)
        {
            var publicState = new CharacterPublicEntryState(new(0, 0, 0, 0, 0, 0, 0, 0, 0),
                new(3), new([]), new(0, 0), new(100, 90, 80, 70, 60, 50, 40, 30, 20, 120, 0, 0),
                new(0, 0), new(0, 0, 0, new(8, 0), 0, 0, [], default, []), 3, 0, new(0, 0, 0));
            var skills = new CharacterSkillsEntryState([new(0, [new(1, 17, 3, [])]), new(1, [])],
                [new(0, Mirror.Page0Sp)], new(0, 0), null, null, Mirror);
            var books = Enumerable.Range(0, 5).Select(index => new CharacterTitleBookCategoryState((byte)index, 0, 0, [])).ToArray();
            var progress = new CharacterProgressionEntryState([], 0, 255, 0, 0, 0, 0, 36, 1, false,
                86, [], new byte[6], [], [new(0, 0, 0, 0, 0), new(1, 0, 0, 0, 0), new(2, 0, 0, 0, 0)], [], []);
            var entry = new CharacterEntryState(character, publicState, new([], [0], 3), skills,
                new([], [], [], []), progress, new([], new(books, [], []), new(0, 0, 0, 0, 0, []), new(0, []), []));
            InventoryContainerType[] types =
                [InventoryContainerType.Main, InventoryContainerType.Avatar, InventoryContainerType.PersonalCargo, InventoryContainerType.Pet];
            return new(new(new(character, 0, "Baseline"u8.ToArray(), Job, 2), new(86, 0), new(188, 0), new(1, 0, 20, 20, 0), at),
                entry, new(character, types.Select(type => new InventoryContainerState(type, 0, [])).ToArray(),
                    [], new([], []), [], new([]), new(0, 0)),
                new(account, new(account, new(InventoryContainerType.AccountCargo, 0, []), [], 0, 0), []),
                new(account, new([], [], [], 0, null), new(0, 0, 0, 0), new([]), new(0, 0, new([86]), []), new([], [], [], 0)),
                new(at, new(offers, DailyChallengeEntryState.Empty, [], null),
                    new(channel.ChannelId, new(1, 0, 20, 20, 0, 0, channel.IsTransient), !channel.IsTransient, channel.CharacterSkillGroup)),
                new(account, character, SessionAdjacentEntryState.Empty));
        }
    }

    private sealed class SkillPoints : ICharacterSkillPointDomainService
    {
        public ValueTask<CharacterSkillPointLedger?> LedgerAsync(CharacterId character, CancellationToken ct,
            SkillGroup group = SkillGroup.Pve) => throw new NotSupportedException();

        public ValueTask<CharacterSkillProtocolMirrorState?> RemainingAsync(CharacterId character, CancellationToken ct) =>
            ValueTask.FromResult<CharacterSkillProtocolMirrorState?>(CharacterContent.Mirror);
    }

    private sealed class QuestContent : IQuestDefinitionSource
    {
        private static readonly QuestDefinition Southern = new(ISouthernDaleQuestDomainService.QuestId, "南部溪谷",
            QuestGrade.Daily, null, null, null, null, null, [], "", "", true, false, null, null, null, null, null, [], [], [], []);

        public ValueTask<IReadOnlyList<QuestDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<QuestDefinition>>([Southern]);

        public ValueTask<QuestDefinition?> GetAsync(int id, CancellationToken ct) =>
            ValueTask.FromResult(id == Southern.QuestId ? Southern : null);

        public ValueTask<IReadOnlyList<TrainingQuestAvailability>> GetTrainingAvailabilityAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TrainingQuestAvailability>>([]);
    }
}
