namespace Dfo.Server.Data.Inventory;

public sealed record EmblemMaterial(BusinessSlot Slot, int ItemId);
public sealed record EmblemCollectionInput(EmblemMaterial Box, BusinessSlot Target, int TargetItemId);
public sealed record EmblemSlotChange(BusinessSlot Slot, ItemSnapshot? Item, bool ReplacesConsumedSlot = false);
public sealed record EmblemOperationReceipt(int ItemId, int Count, IReadOnlyList<EmblemSlotChange> Changes);
public enum EmblemOperationRejection { Invalid, DifferentGrades, EmptySockets, NoRoom }
public sealed record EmblemOperationResult(EmblemOperationReceipt? Receipt, EmblemOperationRejection Rejection = EmblemOperationRejection.Invalid);
