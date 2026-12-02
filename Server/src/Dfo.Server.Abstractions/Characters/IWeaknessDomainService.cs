using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

public interface IWeakness
{
    byte Value { get; }
    ValueTask<int> RecoveryGoldCost(CancellationToken cancellationToken = default);
    ValueTask SetWeakness();
    void Recover();
    void PauseRecovery();
    void ResumeRecovery();
}

public interface IWeaknessDomainService
{
    IWeakness For(CharacterId characterId);
    TimeSpan RecoveryInterval { get; }
    IReadOnlyList<CharacterId> AdvanceRecovery();
    ValueTask<IReadOnlyList<CharacterId>> RetryPendingWeakness(CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyList<CharacterId>>([]);

    /// <summary>The activity that refuses recovering the session's weakness; null when none does.</summary>
    /// <remarks>Any dungeon participation refuses it (admission row Q11).</remarks>
    CharacterActivity? RecoveryConflict(SelectedSessionIdentity session);
}

public interface IWeaknessRuleService
{
    byte? InitialValue(byte level);
    byte RecoverStep(byte value);
    int RecoveryGoldCost(byte level, byte value);
    TimeSpan RecoveryInterval { get; }
}
