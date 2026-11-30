using System;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class DiskItemOffer : ItemTransferOffer
    {
        private readonly ItemDiskData.Entry entry;

        internal string Encoded => entry.Item;
        internal int Cells => entry.Cells;

        internal DiskItemOffer((object Storage, object Candidate) origin, ItemDiskData.Entry entry,
            Func<long> available, Action<long> commit)
            : base(origin, available, () => new ItemInstanceLease(ItemSerialization.Decode(entry.Item, entry.Count), true),
                commit) => this.entry = entry;

        internal T Inspect<T>(Func<GameItem, T> read) => ItemSerialization.Inspect(entry.Item, entry.Count, read);

        internal override bool Matches(TransferExpression<GameItem> expression) => Matches(entry, expression);

        internal static bool Matches(ItemDiskData.Entry entry, TransferExpression<GameItem> expression) =>
            !expression.NeedsItemView && !expression.NeedsValue ? expression.MatchesItem(null)
                : ItemSerialization.Inspect(entry.Item, entry.Count, item =>
                    expression.MatchesItem(() => new PhysicalItem(item)) && expression.MatchesValue(() => item));
    }
}
