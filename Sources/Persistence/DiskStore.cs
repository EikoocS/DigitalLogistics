using System;
using System.Collections.Generic;
using System.Globalization;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Tracing;
using Newtonsoft.Json;

namespace DigitalLogistics.Persistence
{
    internal static class DiskStore
    {
        private static readonly Dictionary<int, DiskLayout> layouts = new();
        private static readonly Dictionary<Guid, DiskPartitionData> partitions = new();
        private static readonly HashSet<int> dirtyLayouts = new();
        private static readonly HashSet<Guid> dirtyPartitions = new();

        private static string ModId => DigitalLogistics.Instance.Manifest.ID;
        private static string LayoutKey(int uid) => "disk." + uid.ToString(CultureInfo.InvariantCulture);
        private static string PartitionKey(Guid id) => $"disk.{id:D}";

        internal static DiskLayout GetLayout(int uid)
        {
            if (uid == 0) return null;
            if (layouts.TryGetValue(uid, out var layout)) return layout;
            var payload = ModHelper.GetModData(ModId, LayoutKey(uid));
            if (payload == null) return null;
            return layouts[uid] = JsonConvert.DeserializeObject<DiskLayout>(payload);
        }

        internal static void SetLayout(int uid, DiskLayout layout)
        {
            layouts[uid] = layout;
            dirtyLayouts.Add(uid);
        }

        internal static T GetPartition<T>(Guid id) where T : DiskPartitionData
        {
            if (partitions.TryGetValue(id, out var partition)) return (T)partition;
            var payload = ModHelper.GetModData(ModId, PartitionKey(id));
            if (payload == null) throw new InvalidOperationException($"Missing disk partition {id:D}.");
            var decoded = DiskPartitionData.Decode<T>(payload);
            decoded.Id = id;
            partitions[id] = decoded;
            return decoded;
        }

        internal static void SetPartition(Guid id, DiskPartitionData partition)
        {
            partition.Id = id;
            partitions[id] = partition;
            dirtyPartitions.Add(id);
        }

        internal static string ReadSnapshot(Guid id) => ModHelper.GetModData(ModId, PartitionKey(id));
        internal static void WriteSnapshot(Guid id, string snapshot) => ModHelper.SetModData(ModId, PartitionKey(id), snapshot);

        internal static void Save()
        {
            var trace = PerformanceTrace.Active;
            foreach (Guid id in dirtyPartitions)
            {
                var timer = new TraceTimer(trace != null);
                var encoded = partitions[id].Encode(trace != null, out var size);
                timer.Pause();
                ModHelper.SetModData(ModId, PartitionKey(id), encoded);
                trace?.RecordDisk(id, size, timer.ElapsedTicks);
            }
            foreach (int uid in dirtyLayouts)
                ModHelper.SetModData(ModId, LayoutKey(uid), JsonConvert.SerializeObject(layouts[uid]));
            dirtyPartitions.Clear();
            dirtyLayouts.Clear();
        }

        internal static void Clear()
        {
            layouts.Clear();
            partitions.Clear();
            dirtyLayouts.Clear();
            dirtyPartitions.Clear();
        }
    }
}
