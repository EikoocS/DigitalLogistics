using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage;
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
            if (!disks.TryGetValue(disk, out var mounted)) mounted = new();
            if (disk.Controller is ItemDiskController item)
            {
                foreach (var (id, data) in item.MountPartitions().ToArray())
                {
                    if (mounted.ContainsKey(id)) continue;
                    var name = string.IsNullOrWhiteSpace(data.Name) ? item.DiskName : data.Name;
                    var provider = SharedProviderRegistry.AcquireDisk(id, data, name, disk);
                    DigitalLogistics.Manager.Register(provider);
                    TrackPartition(disk, mounted, id, provider, () =>
                    {
                        var released = SharedProviderRegistry.ReleaseDisk(id, disk);
                        if (released != null) DigitalLogistics.Manager.Unregister(released);
                    });
                }
            }
            else if (disk.Controller is FluidDiskController fluid)
            {
                foreach (var (id, data) in fluid.MountPartitions().ToArray())
                {
                    if (mounted.ContainsKey(id)) continue;
                    var link = FluidProviderRegistry.AcquireDisk(fluid, id, data);
                    DigitalLogistics.Manager.Register(link.Provider);
                    TrackPartition(disk, mounted, id, link.Provider, () =>
                    {
                        FluidProviderRegistry.Release(link, disk);
                        if (link.Owners.Count == 0) DigitalLogistics.Manager.Unregister(link.Provider);
                    });
                }
            }
            if (mounted.Count > 0) disks[disk] = mounted;
        }

        private static void TrackPartition(AbstractDisk disk, Dictionary<Guid, Action> mounted, Guid id,
            StorageProvider provider, Action release)
        {
            provider.Changed += disk.RefreshCapacityStatus;
            mounted.Add(id, () =>
            {
                provider.Changed -= disk.RefreshCapacityStatus;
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
