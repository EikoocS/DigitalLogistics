using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class DiskItemTransferAdapter : ItemTransferable
    {
        private readonly Guid diskId;
        private readonly ItemDiskData data;
        private readonly Func<bool> canAccess;

        internal DiskItemTransferAdapter(Guid diskId, ItemDiskData data, Func<bool> canAccess) =>
            (this.diskId, this.data, this.canAccess) = (diskId, data, canAccess);

        public bool CanProvide(TransferExpression<GameItem> expression) => Find(expression) != null;

        public IEnumerable<Func<TransferOffer<GameItem>>> Provide(TransferExpression<GameItem> expression)
        {
            if (!canAccess()) yield break;
            foreach (var entry in data.Items.ToArray())
                yield return () =>
                {
                    if (!canAccess() || !CanProvide(entry, expression)) return null;
                    return new DiskItemOffer((diskId, entry.Id), entry, () => canAccess() ? entry.Count : 0, moved =>
                    {
                        entry.Count -= (int)moved;
                        if (entry.Count == 0) data.Items.Remove(entry);
                        DiskStore.SetPartition(diskId, data);
                    });
                };
        }

        public bool CanAccept(TransferOffer<GameItem> offer)
        {
            if (!canAccess() || Equals(offer.Origin.Storage, diskId) || offer.Available <= 0) return false;
            int free = data.CapacityCells - data.UsedCells;
            return offer is DiskItemOffer disk ? disk.Cells > 0 && disk.Cells <= free : free > 0;
        }

        public TransferReceipt Accept(TransferOffer<GameItem> offer, long? max = null)
        {
            if (!canAccess() || Equals(offer.Origin.Storage, diskId) || offer is not ItemTransferOffer itemOffer)
                return default;
            int amount = itemOffer.GetAmount(max);
            int free = data.CapacityCells - data.UsedCells;
            if (amount <= 0 || free <= 0) return default;

            int cells;
            string encoded;
            if (offer is DiskItemOffer disk)
            {
                cells = disk.Cells;
                if (cells <= 0 || cells > free) return default;
                encoded = disk.Encoded;
            }
            else
            {
                var item = offer.Value;
                if (!ItemTransferable.CanMove(item) || !GeneralHelper.IsItemOwned(item) || IsBlocked(item)) return default;
                var children = GraphUtils.FindAllChildrenType<GameItem>(item);
                if (children.Any(IsBlocked) || children.Count > 0 && item.unitCount != 1) return default;
                cells = CountCells(item);
                if (cells <= 0 || cells > free) return default;
                encoded = ItemSerialization.Encode(item);
                if (!itemOffer.Output.Consume(amount)) return default;
            }

            data.Items.Add(new ItemDiskData.Entry
            {
                Id = PlayerStore.Instance.GetUniqueID(),
                Count = amount,
                Cells = cells,
                Item = encoded
            });
            DiskStore.SetPartition(diskId, data);
            return TransferReceipt.Moved(amount);
        }

        private bool CanProvide(ItemDiskData.Entry entry, TransferExpression<GameItem> expression) =>
            entry.Count > 0 && expression.Allows((diskId, entry.Id)) && DiskItemOffer.Matches(entry, expression);

        private ItemDiskData.Entry Find(TransferExpression<GameItem> expression) => canAccess()
            ? data.Items.FirstOrDefault(entry => CanProvide(entry, expression)) : null;

        private static bool IsBlocked(GameItem item) => ItemDiskStorageProvider.Blacklist.Any(rule => rule(item));

        private static int CountCells(GameItem item)
        {
            var shape = item.modifiedShape;
            int cells = 0;
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    if (shape.GetLocal(x, y) == 1) cells++;
            return cells;
        }
    }

    internal sealed class DiskItemOffer : ItemTransferOffer
    {
        private readonly ItemDiskData.Entry entry;

        internal string Encoded => entry.Item;
        internal int Cells => entry.Cells;

        internal DiskItemOffer((object Storage, object Candidate) origin, ItemDiskData.Entry entry,
            Func<long> available, Action<long> commit)
            : base(origin, available, () => new ItemInstanceLease(ItemSerialization.Decode(entry.Item, entry.Count), true),
                commit) => this.entry = entry;

        internal override bool Matches(TransferExpression<GameItem> expression) => Matches(entry, expression);

        internal static bool Matches(ItemDiskData.Entry entry, TransferExpression<GameItem> expression) =>
            !expression.NeedsItemView && !expression.NeedsValue ? expression.MatchesItem(null)
                : ItemSerialization.Inspect(entry.Item, entry.Count, item =>
                    expression.MatchesItem(() => new PhysicalItem(item)) && expression.MatchesValue(() => item));
    }
}
