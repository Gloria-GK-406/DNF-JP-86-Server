using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Protocol.Game.SendChat;

internal static class AdventurerTrainingChat
{
    private static ReadOnlySpan<byte> Prefix => "!raise"u8;

    internal static AdventurerTrainingInput? TryParse(ReadOnlySpan<byte> text)
    {
        if (!text.StartsWith(Prefix) || (text.Length > Prefix.Length && text[Prefix.Length] != (byte)' '))
            return null;

        var arguments = Encoding.UTF8.GetString(text[Prefix.Length..]).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return arguments switch
        {
            ["name", var name] => new(AdventurerTrainingAction.Name, Name: name),
            ["supply"] => new(AdventurerTrainingAction.Supply),
            ["work"] => new(AdventurerTrainingAction.Work),
            ["hobby"] => new(AdventurerTrainingAction.Hobby),
            ["vacation"] => new(AdventurerTrainingAction.Vacation),
            ["swim", var round, var step, var lane] when Number(round, out var roundId)
                && Number(step, out var stepId) && Number(lane, out var laneId) =>
                new(AdventurerTrainingAction.Swim, Round: roundId, Step: stepId, Lane: laneId),
            ["cancel", var round] when Number(round, out var roundId) =>
                new(AdventurerTrainingAction.Cancel, Round: roundId),
            ["restart"] => new(AdventurerTrainingAction.Restart),
            _ => new(AdventurerTrainingAction.Help),
        };
    }

    private static bool Number(string input, out int number) =>
        int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
