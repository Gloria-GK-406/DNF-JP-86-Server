using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingDomainService(AdventurerTrainingRules rules,
    IEventManagementDomainService events, IEventPersistence configurations, IAdventurerTrainingPersistence progress,
    IDailyResetRuleService days, IOnlineCharacterRuntimeDomainService runtime, ICharacterDomainService characters,
    ICharacterActivityAdmission admission, IItemDeliveryDomainService delivery, TimeProvider clock)
    : IAdventurerTrainingDomainService
{
    private const int MaximumCompletions = 5;
    private const int MaximumExperience = 76;
    private const int MaximumPoints = 200;
    private const int MaximumCoins = 100;

    public async ValueTask<string> PlayAsync(SelectedSessionIdentity player, AdventurerTrainingInput input,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await configurations.AcquireWriteAsync(ct);
        if (!await events.IsOpenAsync<AdventurerTrainingEvent>(now, ct))
            return "冒险家养成活动未开放。";

        if (runtime.StandingOf(player) is not { Area.Instance: 0 } standing
            || (rules.TownId != 0 && standing.Area.TownId != rules.TownId)
            || admission.Conflict(ActivityAdmission.AdventurerTraining, player) is not null)
            return "请在允许参与的公共城镇区域操作。";
        if (await characters.Get(player.CharacterId).ProgressAsync(ct) is not { } character
            || character.Level < rules.MinimumLevel)
            return $"冒险家养成需要角色等级达到 {rules.MinimumLevel} 级。";

        var configuration = await configurations.ConfigurationAsync(AdventurerTrainingEvent.Definition.EventId, ct)
            ?? AdventurerTrainingEvent.Definition.InitialConfiguration;
        var original = await progress.ReadAsync(player.AccountId, configuration.SeasonId, ct) ?? new();
        var state = original;
        var expired = state.Round is { } round && round.ExpiresAt <= now;
        if (expired)
            state = state with { Round = null };

        var (next, message) = Apply(state, input, days.PeriodDay(now).DayNumber, now);
        if (next.Experience == MaximumExperience && state.Experience < MaximumExperience)
        {
            var ending = Ending(next);
            next = next with { Completions = next.Completions + 1, LastEnding = ending };
            if (rules.CompletionGold > 0 || rules.CompletionItemId > 0)
            {
                ItemDeliveryGrant[] items = rules.CompletionItemId == 0 ? []
                    : [new(rules.CompletionItemId, rules.CompletionItemCount)];
                var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, items, "冒险家养成奖励", ct,
                    new(MailDeliveryKey: $"adventurer-training:{configuration.SeasonId}:{player.AccountId.Value}:{next.Completions}")
                    {
                        MailBody = $"{next.Name} 已成长到 20 岁，达成「{ending}」。",
                        MailExpiresAt = now.AddDays(15),
                        MailGold = rules.CompletionGold,
                    }).ConfigureAwait(false);
                if (receipt.MailIds.Count != 1 || receipt.MailedCount != items.Sum(item => item.Count))
                    throw new InvalidOperationException("The training completion reward was not fully delivered.");
                message += $" 达成「{ending}」，成年奖励已寄给当前角色。";
            }
            else
                message += $" 达成「{ending}」。";
        }
        if (next != original)
            await progress.SaveAsync(player.AccountId, configuration.SeasonId, next, ct);
        if (next.Experience > state.Experience)
            message += " " + Status(next);
        if (expired)
            message = "上次海底采集已超时。 " + message;
        return message;
    }

    private (AdventurerTrainingProgress State, string Reply) Apply(AdventurerTrainingProgress state,
        AdventurerTrainingInput input, int day, DateTimeOffset now)
    {
        if (input.Action == AdventurerTrainingAction.Help)
        {
            var status = Status(state);
            if (state.Completions >= MaximumCompletions)
                return (state, status + " 本期养成已完成。");
            if (state.Experience == MaximumExperience)
                return (state, status + " 输入 !raise restart 开启下一轮。");
            if (state.Name is not null && state.Round is null)
                status += " 可用 !raise supply、!raise work、!raise hobby、!raise vacation。";
            return (state, status);
        }
        if (state.Round is { } round)
            return InDive(state, round, input);
        if (input.Action is AdventurerTrainingAction.Swim or AdventurerTrainingAction.Cancel)
            return (state, "没有进行中的海底采集。");
        if (state.Completions >= MaximumCompletions)
            return (state, $"本期已完成 {MaximumCompletions} 轮，结局「{state.LastEnding}」。");
        if (state.Name is null)
            return Create(state, input);
        if (state.Experience == MaximumExperience)
            return Restart(state, input);

        return input.Action switch
        {
            AdventurerTrainingAction.Supply => Supply(state, day),
            AdventurerTrainingAction.Work => Work(state),
            AdventurerTrainingAction.Hobby => Hobby(state),
            AdventurerTrainingAction.Vacation => Vacation(state, now),
            _ => (state, "本轮养成还在进行。输入 !raise 查看状态。"),
        };
    }

    private static (AdventurerTrainingProgress, string) Create(AdventurerTrainingProgress state,
        AdventurerTrainingInput input)
    {
        if (input.Action != AdventurerTrainingAction.Name)
            return (state, "请先输入 !raise name 名字。");
        if (input.Name is not { Length: >= 1 and <= 8 } name || !name.All(char.IsLetterOrDigit))
            return (state, "名字须为 1 至 8 个字母、汉字或数字。");
        return (state with { Name = name }, $"已为 {name} 命名。输入 !raise supply 领取当日补给。");
    }

    private static (AdventurerTrainingProgress, string) Restart(AdventurerTrainingProgress state,
        AdventurerTrainingInput input) =>
        input.Action == AdventurerTrainingAction.Restart
            ? (state with { Name = null, Experience = 0, Mood = 10, Work = 0, Hobbies = 0, Vacations = 0 },
                "已开启下一轮。保留本期积分、活动币和已用补给次数，请重新命名。")
            : (state, $"本轮已完成，结局「{state.LastEnding}」。输入 !raise restart 开启下一轮。");

    private (AdventurerTrainingProgress, string) Supply(AdventurerTrainingProgress state, int day)
    {
        if (state.LastSupplyDay >= day)
            return (state, "本账号已领过今日补给。");
        var points = Math.Min(MaximumPoints, state.Points + rules.DailyPoints);
        var coins = Math.Min(MaximumCoins, state.Coins + rules.DailyCoins);
        return (state with { LastSupplyDay = day, Points = points, Coins = coins },
            $"补给已领取，当前活动积分 {points}、活动币 {coins}。");
    }

    private static (AdventurerTrainingProgress, string) Work(AdventurerTrainingProgress state)
    {
        if (Age(state) < 5 || state.Points < 3 || state.Mood < 2)
            return (state, "打工需要 5 岁、3 活动积分和至少 2 点心情。");
        var next = Grow(state with { Work = state.Work + 1, Points = state.Points - 3,
            Mood = state.Mood - 2, Coins = Math.Min(MaximumCoins, state.Coins + 1) }, 8);
        return (next, "打工完成。");
    }

    private static (AdventurerTrainingProgress, string) Hobby(AdventurerTrainingProgress state)
    {
        if (state.Points < 1 || state.Coins < 1)
            return (state, "兴趣活动需要 1 活动积分和 1 活动币。");
        var next = Grow(state with { Hobbies = state.Hobbies + 1, Points = state.Points - 1,
            Coins = state.Coins - 1, Mood = Math.Min(10, state.Mood + 3) }, 6);
        return (next, "兴趣活动完成。");
    }

    private (AdventurerTrainingProgress, string) Vacation(AdventurerTrainingProgress state, DateTimeOffset now)
    {
        if (state.Points < 5 || state.Coins < 2)
            return (state, "休假需要 5 活动积分和 2 活动币。");
        var number = state.RoundNumber + 1;
        var round = AdventurerTrainingDive.Start(now.AddSeconds(rules.RoundSeconds));
        return (state with { Points = state.Points - 5, Coins = state.Coins - 2, RoundNumber = number, Round = round },
            AdventurerTrainingDive.Prompt(number, round));
    }

    private static (AdventurerTrainingProgress, string) InDive(AdventurerTrainingProgress state,
        AdventurerTrainingRound round, AdventurerTrainingInput input)
    {
        var prompt = AdventurerTrainingDive.Prompt(state.RoundNumber, round);
        if (input.Round != state.RoundNumber)
            return (state, prompt);
        if (input.Action == AdventurerTrainingAction.Cancel)
            return (state with { Round = null }, "已结束海底采集，本局没有结算奖励。");
        if (input.Action != AdventurerTrainingAction.Swim || input.Step != round.Step || input.Lane is < 1 or > 3)
            return (state, prompt);

        var nextRound = AdventurerTrainingDive.Swim(round, input.Lane);
        if (nextRound.Step <= AdventurerTrainingDive.Steps)
            return (state with { Round = nextRound }, AdventurerTrainingDive.Prompt(state.RoundNumber, nextRound));
        var next = Grow(state with { Vacations = state.Vacations + 1, Round = null,
            Coins = Math.Min(MaximumCoins, state.Coins + 1 + nextRound.Score / 4),
            Mood = Math.Min(10, state.Mood + 5) }, 9 + nextRound.Score * 2);
        return (next, $"海底采集结束，得分 {nextRound.Score}。");
    }

    private static AdventurerTrainingProgress Grow(AdventurerTrainingProgress state, int experience) =>
        state with { Experience = Math.Min(MaximumExperience, state.Experience + experience) };

    private static int Age(AdventurerTrainingProgress state) => 1 + state.Experience / 4;

    private static string Ending(AdventurerTrainingProgress state) =>
        state.Vacations >= state.Work && state.Vacations >= state.Hobbies ? "海湾探索者"
        : state.Work >= state.Hobbies ? "城镇工匠" : "生活艺术家";

    private static string Status(AdventurerTrainingProgress state)
    {
        if (state.Round is { } round)
            return AdventurerTrainingDive.Prompt(state.RoundNumber, round);
        if (state.Name is null)
            return "输入 !raise name 名字 开始养成。";
        var result = $"{state.Name} {Age(state)} 岁，经验 {state.Experience}/{MaximumExperience}，心情 {state.Mood}，"
            + $"活动积分 {state.Points}，活动币 {state.Coins}，已完成 {state.Completions}/{MaximumCompletions} 轮。";
        return state.LastEnding is { } last ? result + $" 最近结局「{last}」。" : result;
    }
}
