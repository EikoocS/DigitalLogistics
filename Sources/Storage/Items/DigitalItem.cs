using System;
using DigitalLogistics.Storage.Transfers;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Storage.Items
{
    public sealed class DigitalItem : CachedItem, IStoredItem
    {
        private readonly ItemDiskStorageProvider provider;
        private readonly ItemDiskData partition;
        private readonly ItemDiskData.Entry entry;
        public ItemStorageProvider Provider => provider;

        internal DigitalItem(ItemDiskStorageProvider provider, ItemDiskData partition, ItemDiskData.Entry entry)
        {
            this.provider = provider;
            this.partition = partition;
            this.entry = entry;
            ItemSerialization.Inspect(entry.Item, entry.Count, item =>
            {
                CacheProperties(item);
                return 0;
            });
            UniqueId = entry.Id;
        }

        internal override T ReadItem<T>(Func<GameItem, T> read) => VerifyValidity()
            ? ItemSerialization.Inspect(entry.Item, entry.Count, read) : default;

        public override bool VerifyValidity() => provider.Available && entry.Count > 0;
        public override ItemInstanceLease AcquireInstance() => VerifyValidity()
            ? new(ItemSerialization.Decode(entry.Item, entry.Count), true) : null;
        ItemTransferOffer IStoredItem.OpenOffer() => VerifyValidity() ? partition.OpenOffer(entry) : null;
    }
}
