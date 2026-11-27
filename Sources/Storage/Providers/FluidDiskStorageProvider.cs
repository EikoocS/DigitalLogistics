using System;
using DigitalLogistics.Item;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Providers
{
    public sealed class FluidDiskStorageProvider : FluidStorageProvider
    {
        private readonly Guid diskId;
        private readonly FluidDiskData data;
        private readonly FluidDisk disk;
        public override CachedItem Content => new CachedFluidItem(this, disk);

        internal FluidDiskStorageProvider(Guid diskId, FluidDiskData data, FluidDisk disk, string name,
            Func<bool> canAccess)
            : base(canAccess)
        {
            this.diskId = diskId;
            this.data = data;
            this.disk = disk;
            Name = name;
            Filter = data.ReadFilter();
            Priority = data.Priority;
        }

        public override TagState ReadTag(string key) => data.ReadTag(key);
        public override long[] ReadParts() => data.ReadParts();
        internal override long ReadVolumeTag(string key) => data.ReadVolume(key);
        internal override void SetPart(int index, long volumeUL) => data.SetPart(index, volumeUL);
        internal override void ReceiveTemperature(int volumeUL, double temperature) =>
            data.ReceiveTemperature(data.VolumeUL, volumeUL, temperature);
        internal override void Synchronize() { }
        internal override void Commit()
        {
            DiskStore.SetPartition(diskId, data);
            base.Commit();
        }
        protected override void DisposeCore() { }
    }
}
