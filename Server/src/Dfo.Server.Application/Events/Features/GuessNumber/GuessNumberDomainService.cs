using System.Security.Cryptography;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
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
    IStackableActionDefinitionSource actions) : IGuessNumberDomainService
{
    private static int EventId => GuessNumberEvent.Definition.EventId;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct) =>
        npcId != GuessNumberEvent.GuideNpcId
        || (town.Find(session.CharacterId) is { Area: var area }
        && area.TownId == GuessNumberEvent.Guide.TownId && area.AreaId == GuessNumberEvent.Guide.AreaId
        && await CanPlayAsync(session, ct) && await OpenAsync(at, ct) is not null);

    public async ValueTask<GuessNumberState?> ViewAsync(AccountId account, DateTimeOffset at, CancellationToken ct) =>
        await OpenAsync(at, ct) is { } configuration
            ? await ReadAsync(configuration.SeasonId, account, at, ct) : null;

    public async ValueTask<GuessNumberDigitUse> UseDigitAsync(SelectedSessionIdentity session,
        BusinessSlot slot, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (town.Find(session.CharacterId)?.Session != session
            || await characters.Get(session.CharacterId).ProgressAsync(ct) is not { Level: >= GuessNumberEvent.MinimumLevel } character)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess number requires an eligible character in town.");
        await configurations.AcquireWriteAsync(ct);
        var configuration = await OpenAsync(at, ct)
            ?? throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess number is closed.");
        var source = await inventory.SourceAsync(session, slot, at, ct);
        if (await actions.GetAsync(source.ItemId, ct) is not { IsReadable: true, GuessNumberDigit: int operand } definition
            || operand is < -1 or > 9 || source.ItemId != GuessNumberEvent.DigitItem(operand))
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "The source is not a guess-number digit item.");
        if (character.Level < definition.MinimumLevel || character.Level > definition.MaximumLevel
            || definition.ExpiresAtUnixSeconds > 0 && at.ToUnixTimeSeconds() >= definition.ExpiresAtUnixSeconds)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess-number digit item is unavailable.");

        var state = await ReadAsync(configuration.SeasonId, session.AccountId, at, ct);
        var chosen = SelectDigit(state.Digits, operand);
        var applied = await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(slot, source.ItemId, 1)], at, footprint, ct);
        state.Digits[chosen]++;
        if (state.Answer == 0) state = state with { Answer = DrawAnswer() };
        await progress.SaveAsync(configuration.SeasonId, session.AccountId, state, ct);
        return new(applied.Inventory, state, chosen);
    }

    public async ValueTask<GuessNumberResult> PlayAsync(SelectedSessionIdentity session, int action, int guess, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!await CanPlayAsync(session, ct)) return GuessNumberResult.Refused;
        await configurations.AcquireWriteAsync(ct);
        if (await OpenAsync(at, ct) is not { } configuration) return GuessNumberResult.Refused;
        var state = await ReadAsync(configuration.SeasonId, session.AccountId, at, ct);
        var settings = GuessNumberSettings.Read(configuration);
        var rewards = new List<ItemDeliveryGrant>(2);
        int result;
        if (action == 0)
        {
            if (state.DailyWins >= settings.DailyRounds || guess is < 0 or > 99 || guess <= state.Low || guess >= state.High)
                return GuessNumberResult.Refused;
            var tens = guess / 10;
            var units = guess % 10;
            if (state.Digits[tens] < (tens == units ? 2 : 1) || state.Digits[units] == 0) return GuessNumberResult.Refused;
            state.Digits[tens]--;
            state.Digits[units]--;
            if (state.Answer == 0) state = state with { Answer = DrawAnswer() };
            state = state with { TotalAttempts = state.TotalAttempts + 1, RoundAttempts = state.RoundAttempts + 1 };
            if (guess == state.Answer)
            {
                result = guess;
                rewards.Add(new(GuessNumberEvent.Win, 1));
                if (state.RoundAttempts <= 7) rewards.Add(new(GuessNumberEvent.Medal, state.RoundAttempts <= 2 ? 5 : 3));
                state = state with { Answer = DrawAnswer(), DailyWins = state.DailyWins + 1, TotalWins = state.TotalWins + 1,
                    RoundAttempts = 0, High = 100, Low = -1 };
            }
            else
            {
                var high = guess > state.Answer;
                result = high ? -1 : -2;
                state = high ? state with { High = guess } : state with { Low = guess };
                rewards.Add(new(GuessNumberEvent.Miss, 1));
            }
        }
        else
        {
            if (!settings.RewardsEnabled || Claim(state, action) is not { } claim) return GuessNumberResult.Refused;
            (state, var item) = claim;
            rewards.Add(new(item, 1));
            result = 0;
        }

        if (settings.RewardsEnabled)
            await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, rewards, configuration.Title, ct);
        await progress.SaveAsync(configuration.SeasonId, session.AccountId, state, ct);
        return new(result, state);
    }

    private async ValueTask<bool> CanPlayAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        town.Find(session.CharacterId)?.Session == session
        && await characters.Get(session.CharacterId).ProgressAsync(ct) is { Level: >= GuessNumberEvent.MinimumLevel };

    private async ValueTask<EventConfiguration?> OpenAsync(DateTimeOffset at, CancellationToken ct) =>
        await events.IsOpenAsync<GuessNumberEvent>(at, ct) ? await configurations.ConfigurationAsync(EventId, ct) : null;

    private async ValueTask<GuessNumberState> ReadAsync(string season, AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var day = days.PeriodStart(at).ToUnixTimeSeconds();
        var state = await progress.ReadAsync(season, account, ct) ?? GuessNumberState.Empty(day);
        return state.Day == day ? state : state with { Day = day, DailyWins = 0, DailyClaimed = false,
            Answer = 0, RoundAttempts = 0, High = 100, Low = -1 };
    }

    private static int SelectDigit(byte[] digits, int operand)
    {
        if (operand >= 0 && digits[operand] < byte.MaxValue) return operand;
        if (operand == -1)
        {
            var available = Enumerable.Range(0, digits.Length).Where(index => digits[index] < byte.MaxValue).ToArray();
            if (available.Length > 0) return available[RandomNumberGenerator.GetInt32(available.Length)];
        }
        throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Guess-number digit is at capacity.");
    }

    private static int DrawAnswer() => RandomNumberGenerator.GetInt32(1, 100);

    private static (GuessNumberState State, int Item)? Claim(GuessNumberState state, int action) => action switch
    {
        1 when state.DailyWins > 0 && !state.DailyClaimed => (state with { DailyClaimed = true }, GuessNumberEvent.Daily),
        2 when state.TotalAttempts >= 99 && (state.Milestones & 1) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 1) }, GuessNumberEvent.Attempts),
        3 when state.TotalWins >= 15 && (state.Milestones & 2) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 2) }, GuessNumberEvent.Wins15),
        4 when state.TotalWins >= 25 && (state.Milestones & 4) == 0 =>
            (state with { Milestones = (byte)(state.Milestones | 4) }, GuessNumberEvent.Wins25),
        _ => null,
    };
}
