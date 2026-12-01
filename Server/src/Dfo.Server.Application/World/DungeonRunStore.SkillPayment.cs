using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed class SkillPaymentService(DungeonRunStore runs)
    {
        internal void Record(SelectedSessionIdentity session, long ordinal, int cubes)
        {
            GameplayWriteAssertion.Writing(nameof(SkillPaymentService) + "." + nameof(Record));
            lock (runs.gate)
                if (runs.RunOf(session.CharacterId) is { } run && IsFighting(run, session.CharacterId))
                    run.ProgressFor(session.CharacterId).PendingSkillPayment = new(session, run.RoomVersion, ordinal, cubes);
        }

        internal bool HasPayment(SelectedSessionIdentity session, long castOrdinal)
        {
            lock (runs.gate)
                return runs.RunOf(session.CharacterId) is { } run && Match(run, session, castOrdinal) is not null;
        }

        internal int? Take(SelectedSessionIdentity session, long castOrdinal)
        {
            GameplayWriteAssertion.Writing(nameof(SkillPaymentService) + "." + nameof(Take));
            lock (runs.gate)
            {
                if (runs.RunOf(session.CharacterId) is not { } run || Match(run, session, castOrdinal) is not { } payment)
                    return null;
                run.ProgressFor(session.CharacterId).PendingSkillPayment = null;
                return payment.Cubes;
            }
        }

        private static SkillPayment? Match(DungeonRunAggregate run, SelectedSessionIdentity session, long castOrdinal) =>
            IsFighting(run, session.CharacterId) && run.ProgressFor(session.CharacterId).PendingSkillPayment is { } payment
                && payment.Session == session && payment.RoomVersion == run.RoomVersion && payment.Ordinal == castOrdinal - 1
                ? payment : null;

        private static bool IsFighting(DungeonRunAggregate run, CharacterId character) =>
            !run.Layout.IsPractice && run.ReadyParticipants.Contains(character) && !run.DeadParticipants.Contains(character)
            && !run.Cells[run.CurrentCell].ClearOpen && run.ProgressFor(character) is { IsSettled: false, Released: false };
    }
}
