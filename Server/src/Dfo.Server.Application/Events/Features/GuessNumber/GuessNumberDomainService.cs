using System.Security.Cryptography;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class GuessNumberDomainService(IEventManagementDomainService events, IEventPersistence configurations,
    IGuessNumberPersistence progress, IDailyResetRuleService days, ICharacterDomainService characters,
    ITownAreaDomainService town, IOpeningInventoryDomainService inventory, IItemDeliveryDomainService delivery,
    GuessNumberRuleService rules) : IGuessNumberDomainService
{
    private static int EventId => GuessNumberEvent.Definition.EventId;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct) =>
        !rules.IsGuide(npcId)
        || (town.Find(session.CharacterId) is { Area: var area }
        && rules.IsGuideArea(area.TownId, area.AreaId)
        && await CanPlayAsync(session, ct) && await OpenAsync(at, ct) is not null);

    public async ValueTask<GuessNumberState?> ViewAsync(AccountId account, DateTimeOffset at, CancellationToken ct) =>
        await OpenAsync(at, ct) is { } configuration
            ? await ReadAsync(configuration.SeasonId, account, at, ct) : null;

    public async ValueTask<GuessNumberDigitUse> UseDigitAsync(SelectedSessionIdentity session,
        BusinessSlot slot, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (town.Find(session.CharacterId)?.Session != session
            || await characters.Get(session.CharacterId).ProgressAsync(ct) is not { } character
            || !rules.CanPlay(character.Level))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess number requires an eligible character in town.");
        await configurations.AcquireWriteAsync(ct);
        var configuration = await OpenAsync(at, ct)
            ?? throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess number is closed.");
        var source = await inventory.SourceAsync(session, slot, at, ct);
        var operand = await rules.ReadDigitOperandAsync(source.ItemId, character.Level, at, ct);
        var state = await ReadAsync(configuration.SeasonId, session.AccountId, at, ct);
        var (updated, digit) = rules.AddDigit(state, operand, RandomNumberGenerator.GetInt32);
        var applied = await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(slot, source.ItemId, 1)], at, footprint, ct);
        await progress.SaveAsync(configuration.SeasonId, session.AccountId, updated, ct);
        return new(applied.Inventory, updated, digit);
    }

    public async ValueTask<GuessNumberResult> PlayAsync(SelectedSessionIdentity session, int action, int guess, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!await CanPlayAsync(session, ct)) return GuessNumberResult.Refused;
        await configurations.AcquireWriteAsync(ct);
        if (await OpenAsync(at, ct) is not { } configuration) return GuessNumberResult.Refused;
        var state = await ReadAsync(configuration.SeasonId, session.AccountId, at, ct);
        if (rules.Play(configuration, state, action, guess, RandomNumberGenerator.GetInt32) is not { } played)
            return GuessNumberResult.Refused;

        if (played.Rewards.Count != 0)
            await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, played.Rewards, configuration.Title, ct);
        await progress.SaveAsync(configuration.SeasonId, session.AccountId, played.State, ct);
        return new(played.Result, played.State);
    }

    private async ValueTask<bool> CanPlayAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        town.Find(session.CharacterId)?.Session == session
        && await characters.Get(session.CharacterId).ProgressAsync(ct) is { } character
        && rules.CanPlay(character.Level);

    private async ValueTask<EventConfiguration?> OpenAsync(DateTimeOffset at, CancellationToken ct) =>
        await events.IsOpenAsync<GuessNumberEvent>(at, ct) ? await configurations.ConfigurationAsync(EventId, ct) : null;

    private async ValueTask<GuessNumberState> ReadAsync(string season, AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var day = days.PeriodStart(at).ToUnixTimeSeconds();
        return rules.ForDay(await progress.ReadAsync(season, account, ct), day);
    }
}
