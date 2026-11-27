using System;
using System.Collections.Generic;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;

namespace DigitalLogistics.Item.Controller
{
    internal abstract class AbstractDiskController : Controller<AbstractDisk>
    {
        public AbstractDisk Item { get; }
        internal abstract double UsedCapacity { get; }
        internal string DiskName => CustomDiskName() ?? Item.GetDisplayName();

        protected AbstractDiskController(AbstractDisk item) => Item = item;

        internal (string CustomName, double Used, int Total) ReadCapacity() =>
            (CustomDiskName(), UsedCapacity, Item.Capacity);

        protected IEnumerable<(Guid Id, T Data)> ReadPartitions<T>() where T : DiskPartitionData =>
            ReadPartitions<T>(DiskStore.GetLayout(Item.uniqueId));

        private static IEnumerable<(Guid Id, T Data)> ReadPartitions<T>(DiskLayout layout) where T : DiskPartitionData
        {
            if (layout == null) yield break;
            foreach (var id in layout.Partitions)
                yield return (id, DiskStore.GetPartition<T>(id));
        }

        protected IEnumerable<(Guid Id, T Data)> MountPartitions<T>(Func<T> create) where T : DiskPartitionData
        {
            if (Item.Capacity == 0) yield break;
            var layout = DiskStore.GetLayout(Item.uniqueId);
            if (layout == null || layout.Partitions.Count == 0)
            {
                var data = create();
                yield return (AddPartition(data), data);
                yield break;
            }
            foreach (var partition in ReadPartitions<T>(layout)) yield return partition;
        }

        protected Guid AddPartition(DiskPartitionData data)
        {
            int uid = Item.GetUniqueID();
            var layout = DiskStore.GetLayout(uid) ?? new DiskLayout();
            var id = Guid.NewGuid();
            DiskStore.SetPartition(id, data);
            layout.Partitions.Add(id);
            DiskStore.SetLayout(uid, layout);
            if (Item.parentInventory?.GetParentItem() is StorageDrive drive)
                drive.Controller.RefreshDiskPartitions(Item);
            return id;
        }

        protected static void ValidatePartitionCapacity(long capacity, long used, long available)
        {
            if (capacity <= 0 || capacity < used || capacity > available)
                throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        private string CustomDiskName()
        {
            string customName = DiskStore.GetLayout(Item.uniqueId)?.Name;
            return string.IsNullOrWhiteSpace(customName) || customName == Item.GetDisplayName() ? null : customName;
        }
    }
}
