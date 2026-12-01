using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Parties;

internal sealed class AuraPartyTeleportRuleService(IAuraPartyTeleportContentSource content)
{
    public BusinessSlot WornAuraSlot => new(BusinessInventorySpace.WornAvatar, 9);

    public DateTimeOffset ConfirmationDeadline(DateTimeOffset now) => now.AddSeconds(10);

    public (ItemIdentity Uid, TimeSpan Cooldown)? Evaluate(ItemReference? worn, DateTimeOffset now)
    {
        if (worn is not { ItemUid: { } uid, Snapshot: { AvatarDetail.DeleteDate: 0 } snapshot }
            || snapshot.Lifetime.IsExpired(now)
            || content.CooldownOf(worn.ItemId) is not { } cooldown)
            return null;

        return (uid, cooldown);
    }
}
