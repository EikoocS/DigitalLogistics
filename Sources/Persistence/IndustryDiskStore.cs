using System;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Persistence
{
    internal static class IndustryDiskStore
    {
        [ThreadStatic] private static IndustryDisk snapshotRoot;
        [ThreadStatic] private static IndustryDisk restoringDisk;

        internal static bool IncludesContents(IndustryDisk disk) => ReferenceEquals(snapshotRoot, disk);

        internal static void Save(IndustryDisk disk)
        {
            int uid = disk.GetUniqueID();
            string snapshot;
            snapshotRoot = disk;
            try { snapshot = ItemSerialization.EncodeSnapshot(disk); }
            finally { snapshotRoot = null; }

            var layout = DiskStore.GetLayout(uid) ?? new DiskLayout();
            if (layout.Partitions.Count == 0)
            {
                layout.Partitions.Add(Guid.NewGuid());
                DiskStore.SetLayout(uid, layout);
            }
            DiskStore.WriteSnapshot(layout.Partitions[0], new IndustryDiskData(snapshot).Encode());
        }

        internal static bool Restore(IndustryDisk disk)
        {
            var layout = DiskStore.GetLayout(disk.uniqueId);
            if (layout == null || layout.Partitions.Count == 0) return false;
            var id = layout.Partitions[0];
            string payload = DiskStore.ReadSnapshot(id)
                ?? throw new InvalidOperationException($"Missing industry disk snapshot {id:D}.");
            string snapshot = IndustryDiskData.Decode(payload).Snapshot;
            restoringDisk = disk;
            try
            {
                var carrier = ItemSerialization.DecodeSnapshot(snapshot, root => disk.Controller.TakeArea((IndustryDisk)root));
                carrier.uniqueId = 0;
                carrier.Destroy();
            }
            finally { restoringDisk = null; }
            return true;
        }

        internal static IndustryDisk TakeRestoringDisk()
        {
            var disk = restoringDisk;
            restoringDisk = null;
            return disk;
        }
    }
}
