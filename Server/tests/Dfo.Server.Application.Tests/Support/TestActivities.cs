using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Support;

/// <summary>The real activity admission for a judgement a test builds by hand.</summary>
/// <remarks>
/// The admission reads the activity store alone, so a test that arranges an occupancy arranges it in the store the
/// owner writes, either through the real owner over <c>activities</c> or by writing the store as that owner would.
/// </remarks>
internal static class TestActivities
{
    /// <summary>The admission for which exactly <paramref name="current"/> are their accounts' current selections.</summary>
    /// <param name="activities">The store the owners of the test write, when they hold anything; else one nobody writes.</param>
    public static ICharacterActivityAdmission Admission(IReadOnlyList<SelectedSessionIdentity> current, CharacterActivityStore? activities = null)
    {
        var sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, args) =>
            method.Name == nameof(ISelectedSessionDomainService.Find) && args?[0] is Data.Accounts.AccountId account
                ? current.FirstOrDefault(session => session.AccountId == account)
                : null);
        return new CharacterActivityAdmission(new CharacterActivityReading(sessions, activities ?? new(TestRequired.TransactionScope(), sessions)));
    }
}
