using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class GuessNumberEvent(GuessNumberRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public const int DigitalBox = 490001893;
    internal const int MinimumLevel = 17;
    internal const int GuideNpcId = 20157;
    internal static TownNpcPlacement Guide { get; } = new(2, 2, new(650, 208) { NpcId = GuideNpcId }, FacesLeft: true);
    internal const int FirstDigit = 490001902;
    internal const int Win = 490001891;
    internal const int Miss = 490001874;
    internal const int Medal = 490001872;
    internal const int Daily = 490001892;
    internal const int Attempts = 490001876;
    internal const int Wins15 = 490001877;
    internal const int Wins25 = 490001878;

    public static ManagedEventDefinition Definition { get; } = new(2359, "guess-number",
        new(0, "initial", false, "决战人工智能", "猜数", "从城镇底部活动入口打开猜数窗口。",
            "", "", null, null) { Parameters = JsonSerializer.SerializeToElement(new GuessNumberSettings()) }, SupportsNewSeason: true)
    {
        TownNpcs = [new(Guide)],
        Deployment = new("GuessNumber") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    internal static int DigitItem(int digit) => digit == -1 ? DigitalBox : FirstDigit + digit;

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public JsonElement ConfigureParameters(JsonElement? submitted) => rules.ConfigureParameters(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => rules.DescribeParameters(configuration);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(configuration, ct);
}

internal static class GuessNumberRegistration
{
    internal static void AddGuessNumber(this IServiceCollection services)
    {
        services.AddSingleton<GuessNumberRuleService>();
        services.AddManagedEvent<GuessNumberEvent>();
        services.AddSingleton<IGuessNumberDomainService, GuessNumberDomainService>();
        services.AddNpcShopParticipant<IGuessNumberDomainService>([GuessNumberEvent.GuideNpcId], [],
            (guess, visit, ct) => guess.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<IWorldDropContribution, GuessNumberWorldDrop>();
    }
}
