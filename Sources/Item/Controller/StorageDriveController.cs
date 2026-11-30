using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Transfers;
using DigitalLogistics.Tracing;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class StorageDriveController : Controller<StorageDrive>
    {
        private static readonly HashSet<StorageDriveController> active = new();
        private readonly GameInventory inventory;
        private readonly Dictionary<AbstractDisk, Dictionary<Guid, Action>> disks = new();
        private IEnumerable<IndustryDisk> IndustryDisks => inventory.childItems.OfType<IndustryDisk>();
        internal static event Action IndustryDisksChanged;

        public StorageDrive Item { get; }

        internal StorageDriveController(StorageDrive item, GameInventory inventory) =>
            (Item, this.inventory) = (item, inventory);

        internal static IEnumerable<IndustryDisk> MountedIndustryDisks() =>
            active.SelectMany(drive => drive.IndustryDisks.Where(drive.IsMounted));

        internal bool IsMounted(IndustryDisk disk) => active.Contains(this)
            && disk.parentInventory == inventory && disk.Controller.IsMaterialized && !ItemAccess.IsBlocked(disk);

        internal void OnDiskInventoryChanged(GameItem item, GameInventory _, SlotMarker __)
        {
            if (item is IndustryDisk)
            {
                if (active.Contains(this))
                {
                    RefreshIndustryDisks();
                    IndustryDisksChanged?.Invoke();
                }
            }
            else RefreshDisks();
            Item.Validate();
        }

        internal void Connect()
        {
            if (!DigitalLogistics.Instance.Enabled || SaveManager.IsDecoding || Item.parentInventory == null) return;
            var trace = PerformanceTrace.Active;
            var timer = new TraceTimer(trace != null);
            try
            {
                bool connected = active.Add(this);
                RefreshDisks();
                RefreshIndustryDisks();
                if (connected && IndustryDisks.Any()) IndustryDisksChanged?.Invoke();
            }
            finally { trace?.RecordDriveConnection(timer.ElapsedTicks); }
        }

        private void RefreshDisks()
        {
            if (SaveManager.IsDecoding || !active.Contains(this)) return;
            var desired = inventory.childItems.OfType<AbstractDisk>().ToHashSet();
            foreach (var disk in disks.Keys.Except(desired).ToArray()) UnmountDisk(disk);
            foreach (var disk in desired)
                if (!disks.ContainsKey(disk)) MountDisk(disk);
        }

        private void RefreshIndustryDisks()
        {
            if (LogisticsSession.Loading || SaveManager.IsDecoding) return;
            foreach (var disk in IndustryDisks)
                if (!ItemAccess.IsBlocked(disk)) disk.Controller.Mount();
        }

        internal static void RestoreIndustryDisks()
        {
            foreach (var drive in active) drive.RefreshIndustryDisks();
            IndustryDisksChanged?.Invoke();
        }

        internal static void SaveIndustryDisks()
        {
            foreach (var disk in active.SelectMany(drive => drive.IndustryDisks))
                if (disk.Controller.IsMaterialized) IndustryDiskStore.Save(disk);
        }

        internal void RefreshDiskPartitions(AbstractDisk disk)
        {
            if (disks.ContainsKey(disk)) MountDisk(disk);
        }

        private void MountDisk(AbstractDisk disk)
        {
            if (ItemAccess.IsBlocked(disk)) return;
            if (!disks.TryGetValue(disk, out var mounted)) disks.Add(disk, mounted = new());
            if (disk.Controller is ItemDiskController item)
            {
                foreach (var (id, partition) in item.MountPartitions().ToArray())
                {
                    if (mounted.ContainsKey(id)) continue;
                    var filter = partition.ReadFilter();
                    if (partition.Attach(disk))
                    {
                        var name = string.IsNullOrWhiteSpace(partition.Name) ? item.DiskName : partition.Name;
                        TransferNetwork.Items.Set(partition, new(partition, partition.Priority, filter));
                        DigitalLogistics.Manager.RegisterDisk(partition, name, filter);
                    }
                    TrackPartition(disk, mounted, partition, () =>
                    {
                        if (!partition.Detach(disk)) return;
                        TransferNetwork.Items.Remove(partition);
                        DigitalLogistics.Manager.UnregisterDisk(partition);
                    });
                }
            }
            else if (disk.Controller is FluidDiskController fluid)
            {
                foreach (var (id, partition) in fluid.MountPartitions().ToArray())
                {
                    if (mounted.ContainsKey(id)) continue;
                    var filter = partition.ReadFilter();
                    if (partition.Attach(disk))
                        TransferNetwork.Fluids.Set(partition, new(partition, partition.Priority, filter));
                    TrackPartition(disk, mounted, partition, () =>
                    {
                        if (partition.Detach(disk)) TransferNetwork.Fluids.Remove(partition);
                    });
                }
            }
        }

        private static void TrackPartition(AbstractDisk disk, Dictionary<Guid, Action> mounted,
            DiskPartitionData partition, Action release)
        {
            partition.Changed += disk.RefreshCapacityStatus;
            mounted.Add(partition.Id, () =>
            {
                partition.Changed -= disk.RefreshCapacityStatus;
                release();
            });
            disk.RefreshCapacityStatus();
        }

        private void UnmountDisk(AbstractDisk disk)
        {
            foreach (var release in disks[disk].Values) release();
            disks.Remove(disk);
        }

        internal void Disconnect(bool saveIndustry = true)
        {
            bool connected = active.Contains(this);
            var industryDisks = connected ? IndustryDisks.ToArray() : Array.Empty<IndustryDisk>();
            foreach (var disk in industryDisks) disk.Controller.Unmount(saveIndustry);
            active.Remove(this);
            foreach (var disk in disks.Keys.ToArray()) UnmountDisk(disk);
            if (industryDisks.Length != 0) IndustryDisksChanged?.Invoke();
        }

        internal static void ClearConnections(bool saveIndustry)
        {
            foreach (var drive in active.ToArray()) drive.Disconnect(saveIndustry);
        }
    }
}
