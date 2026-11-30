using System;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class DiskItemOffer : ItemTransferOffer
    {
        private readonly ItemDiskData.Entry entry;

        protected override string Identifier => entry.Identifier;
        internal string Encoded => entry.Item;
        internal int Cells => entry.Cells;

        internal DiskItemOffer((object Storage, object Candidate) origin, ItemDiskData.Entry entry,
            Func<long> available, Action<long> commit)
            : base(origin, available, () => ItemSerialization.OpenTemporary(entry.Item, entry.Count),
                commit) => this.entry = entry;

        protected override int Place(SlotMarker slot, int amount, ItemInstanceLease instance)
        {
            if (slot.targetItem != null) return base.Place(slot, amount, instance);
            if (slot.inventory == null || slot.itemGridShape == null) return 0;
            if (slot.inventory is GameGridScrollableInventory { alwaysStack: true } scrollable)
            {
                var item = instance.Item;
                var shape = item.modifiedShape;
                int count = item.unitCount;
                item.unitCount = amount;
                item.modifiedShape = new GridShapeBuilder(shape).SetTransform(slot.itemGridShape);
                if (scrollable.FastStackUnchecked(item) is { } target)
                {
                    slot.targetItem = target;
                    return amount;
                }
                item.unitCount = count;
                item.modifiedShape = shape;
            }

            using var placed = ItemSerialization.OpenForPlacement(entry.Item, entry.Count);
            placed.Item.unitCount = amount;
            slot.item = placed.Item;
            int moved = slot.TryAcceptOnce(amount);
            if (moved > 0 && placed.Item.parentInventory == slot.inventory) placed.Detach();
            return moved;
        }

        internal T Inspect<T>(Func<GameItem, T> read) => ItemSerialization.Inspect(entry.Item, entry.Count, read);
    }
}
