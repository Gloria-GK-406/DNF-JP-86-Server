using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum AdventurerTrainingAction
{
    Help,
    Name,
    Supply,
    Work,
    Hobby,
    Vacation,
    Swim,
    Cancel,
    Restart,
}

public sealed record AdventurerTrainingInput(AdventurerTrainingAction Action, string? Name = null,
    int Round = 0, int Step = 0, int Lane = 0);

public interface IAdventurerTrainingDomainService
{
    ValueTask<string> PlayAsync(SelectedSessionIdentity player, AdventurerTrainingInput input, CancellationToken ct);
}

public sealed record AdventurerTrainingProgress(
    string? Name = null, int Experience = 0, int Mood = 10, int Points = 0, int Coins = 0,
    int LastSupplyDay = -1, int Completions = 0, int Work = 0, int Hobbies = 0, int Vacations = 0,
    string? LastEnding = null, int RoundNumber = 0, AdventurerTrainingRound? Round = null);

public sealed record AdventurerTrainingRound(int Step, int Score, int Air, int PearlLane, int FishLane,
    DateTimeOffset ExpiresAt);

public interface IAdventurerTrainingPersistence
{
    ValueTask<AdventurerTrainingProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, AdventurerTrainingProgress progress, CancellationToken ct);
}
