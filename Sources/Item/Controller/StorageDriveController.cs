using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Disks;
using DigitalLogistics.Tracing;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class StorageDriveController : Controller<StorageDrive>
    {
        private static readonly HashSet<StorageDriveController> active = new();
        private readonly GameInventory inventory;
        private readonly Dictionary<AbstractDisk, Action> disks = new();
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

        private void MountDisk(AbstractDisk disk)
        {
            if (ItemAccess.IsBlocked(disk)) return;
            if (disk is ItemDisk itemDisk)
            {
                var data = itemDisk.Controller.GetStorage();
                if (data == null) return;
                var id = itemDisk.Controller.DiskId.Value;
                var provider = SharedProviderRegistry.AcquireDisk(id, data, itemDisk.Capacity,
                    itemDisk.Controller.DiskName, itemDisk.Controller.Filter, itemDisk);
                DigitalLogistics.Manager.Register(provider);
                TrackDisk(disk, provider, () =>
                {
                    var released = SharedProviderRegistry.ReleaseDisk(id, itemDisk);
                    if (released != null) DigitalLogistics.Manager.Unregister(released);
                });
            }
            else if (disk is FluidDisk fluidDisk)
            {
                var link = FluidProviderRegistry.Acquire(fluidDisk);
                if (link == null) return;
                DigitalLogistics.Manager.Register(link.Provider);
                TrackDisk(disk, link.Provider, () =>
                {
                    FluidProviderRegistry.Release(link, fluidDisk);
                    if (link.Owners.Count == 0) DigitalLogistics.Manager.Unregister(link.Provider);
                });
            }
        }

        private void TrackDisk(AbstractDisk disk, StorageProvider provider, Action release)
        {
            provider.Changed += disk.RefreshCapacityStatus;
            disks.Add(disk, () =>
            {
                provider.Changed -= disk.RefreshCapacityStatus;
                release();
            });
            disk.RefreshCapacityStatus();
        }

        private void UnmountDisk(AbstractDisk disk)
        {
            disks[disk]();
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
