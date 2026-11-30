using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage.Indexables;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Transfers;
using Newtonsoft.Json;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class ItemDiskData : DiskPartitionData, Indexable<ItemDiskData.Entry>, ItemTransferable
    {
        internal sealed class Entry
        {
            public int Id;
            public int Count;
            public int Cells;
            public string Item;

            private string identifier;
            internal string Identifier => identifier ??= ItemSerialization.ReadIdentifier(Item);
        }

        [JsonProperty("capacityCells", Required = Required.Always)]
        internal int CapacityCells { get; set; }

        [JsonProperty("items")]
        private readonly List<Entry> items = new();

        internal static IList<Predicate<GameItem>> Blacklist { get; } = new List<Predicate<GameItem>>
        {
            item => item.IsTag("SYSTEM_TAG") && item.HaveType("STORAGE"),
            item => item.IsTag("ITEM_HIDDEN_TAG") && item.HaveType("STORAGE"),
            item => item.IsTag(ContainerHelper.BACKPACK_TAG) || item.IsTag("backpack"),
            item => item.IsTag(LouToyBoxHelper.TOY_BOX_TAG),
            item => item.IsTag(LockHelper.LOCKED_CONTAINER_TAG) || item.HaveType("SUPPLY_CRATE")
                || item.identifier == "luxury_supply_crate"
        };

        internal int UsedCells => items.Sum(item => item.Cells);
        public event Action<Entry> UnitAdded;
        public event Action<Entry> UnitChanged;
        public event Action<Entry> UnitRemoved;

        public IEnumerable<Entry> Enumerate() => items.ToArray();
        public bool Contains(int id) => items.Any(entry => entry.Id == id);

        public bool CanProvide(TransferExpression<GameItem> expression)
        {
            if (!expression.CanMatch || !Available) return false;
            foreach (var entry in items)
            {
                using var offer = OpenCandidate(entry, expression);
                if (offer != null) return true;
            }
            return false;
        }

        public IEnumerable<Func<TransferOffer<GameItem>>> Provide(TransferExpression<GameItem> expression)
        {
            if (!expression.CanMatch || !Available) yield break;
            foreach (var entry in Enumerate())
                yield return () => OpenCandidate(entry, expression);
        }

        internal DiskItemOffer OpenOffer(Entry entry) => Available && entry.Count > 0
            ? new DiskItemOffer((this, entry.Id), entry, () => Available ? entry.Count : 0, moved =>
            {
                entry.Count -= (int)moved;
                if (entry.Count == 0)
                {
                    items.Remove(entry);
                    SaveChanges();
                    UnitRemoved?.Invoke(entry);
                }
                else
                {
                    SaveChanges();
                    UnitChanged?.Invoke(entry);
                }
            }) : null;

        public bool CanAccept(TransferOffer<GameItem> offer)
        {
            if (!Available || ReferenceEquals(offer.Origin.Storage, this) || offer is not ItemTransferOffer itemOffer)
                return false;
            return PrepareInput(itemOffer, itemOffer.GetAmount(null)).Amount > 0;
        }

        public TransferReceipt Accept(TransferOffer<GameItem> offer, long? max = null)
        {
            if (!Available || ReferenceEquals(offer.Origin.Storage, this) || offer is not ItemTransferOffer itemOffer)
                return default;

            var (entry, encoded, cells, amount) = PrepareInput(itemOffer, itemOffer.GetAmount(max));
            if (amount <= 0 || itemOffer is not DiskItemOffer && !itemOffer.Consume(amount)) return default;

            if (entry == null)
            {
                entry = new Entry { Id = PlayerStore.Instance.GetUniqueID(), Count = amount, Cells = cells, Item = encoded };
                items.Add(entry);
                SaveChanges();
                UnitAdded?.Invoke(entry);
            }
            else
            {
                entry.Count += amount;
                SaveChanges();
                UnitChanged?.Invoke(entry);
            }
            return TransferReceipt.Moved(amount);
        }

        private DiskItemOffer OpenCandidate(Entry entry, TransferExpression<GameItem> expression)
        {
            if (!expression.Allows((this, entry.Id))) return null;
            var offer = OpenOffer(entry);
            if (offer == null) return null;
            bool matches = false;
            try { return (matches = offer.Matches(expression)) ? offer : null; }
            finally { if (!matches) offer.Dispose(); }
        }

        private (Entry Stack, string Encoded, int Cells, int Amount) PrepareInput(ItemTransferOffer offer, int amount)
        {
            if (amount <= 0) return default;

            Entry stack;
            int cells;
            string encoded;
            if (offer is DiskItemOffer disk)
            {
                cells = disk.Cells;
                encoded = disk.Encoded;
                stack = items.Any(entry => entry.Item == encoded && entry.Count < int.MaxValue)
                    ? disk.Inspect(item => GraphUtils.FindAllChildrenType<GameItem>(item).Count == 0
                        ? FindStack(item, encoded) : null)
                    : null;
            }
            else
            {
                var item = offer.Value;
                if (!ItemTransferable.CanMove(item) || !GeneralHelper.IsItemOwned(item) || IsBlocked(item)) return default;
                var children = GraphUtils.FindAllChildrenType<GameItem>(item);
                if (children.Any(IsBlocked) || children.Count > 0 && item.unitCount != 1) return default;
                cells = CountCells(item);
                encoded = ItemSerialization.Encode(item);
                stack = children.Count == 0 ? FindStack(item, encoded) : null;
            }

            if (stack != null) amount = Math.Min(amount, int.MaxValue - stack.Count);
            else if (cells <= 0 || cells > CapacityCells - UsedCells) return default;
            return (stack, encoded, cells, amount);
        }

        private Entry FindStack(GameItem item, string encoded)
        {
            if (item.mayStackItemFunc == null) return null;
            return items.FirstOrDefault(candidate => candidate.Count < int.MaxValue && candidate.Item == encoded
                && ItemSerialization.Inspect(candidate.Item, candidate.Count, target => target.MayStack(item)));
        }

        private static bool IsBlocked(GameItem item) => Blacklist.Any(rule => rule(item));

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
}
