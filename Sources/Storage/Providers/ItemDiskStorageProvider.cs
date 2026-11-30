using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Indexables;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Providers
{
    public sealed class ItemDiskStorageProvider : ItemStorageProvider
    {
        internal ItemDiskStorageProvider(ItemDiskData partition) : base(() => partition.Available)
        {
            Indexable<ItemDiskData.Entry> source = partition;
            BindIndex(source, entry => entry.Id, entry => new DigitalItem(this, partition, entry));
        }
    }
}
