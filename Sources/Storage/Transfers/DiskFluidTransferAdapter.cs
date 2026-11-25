using System;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Disks;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class DiskFluidTransferAdapter : FluidTransferable, IFluidTransferStorage
    {
        private readonly Guid id;
        private readonly StorageDiskData data;
        private readonly FluidDisk disk;
        private readonly Func<bool> canAccess;
        private readonly FluidTransferOperations transfer;

        internal DiskFluidTransferAdapter(Guid id, StorageDiskData data, FluidDisk disk, Func<bool> canAccess)
        {
            (this.id, this.data, this.disk, this.canAccess) = (id, data, disk, canAccess);
            transfer = new(this);
        }

        public bool CanProvide(TransferExpression<GameFluid> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameFluid> offer) => transfer.CanAccept(offer);
        public TransferOffer<GameFluid> Provide(TransferExpression<GameFluid> expression) => transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max = null) => transfer.Accept(offer, max);

        object IFluidTransferStorage.Identity => id;
        bool IFluidTransferStorage.Available => canAccess();
        long IFluidTransferStorage.CapacityUL => CapacityUL;
        double IFluidTransferStorage.Temperature => Temperature;
        GameItem IFluidTransferStorage.PhysicalContainer => null;

        private long CapacityUL => ReadVolumeTag(WaterHelper.LIQUID_CONTAINER_CAPACITY);
        private double Temperature => ReadTag(ChemicalHelper.CONTAINER_TEMP_TAG)?.GetDouble() ?? 0;

        CachedItem IFluidTransferStorage.ReadContent(GameFluid sample) => new ContentView(this, sample);
        long[] IFluidTransferStorage.ReadParts() => Liquid.Liquids.Select(liquid => ReadVolumeTag(liquid.currentPart)).ToArray();
        void IFluidTransferStorage.SetPart(int index, long volumeUL) => SetPart(index, volumeUL);

        private void SetPart(int index, long volumeUL) =>
            data.Fluid.GetTag(Liquid.Liquids[index].currentPart).Enable().SetLong(volumeUL);

        void IFluidTransferStorage.AddParts(long[] current, int[] added, int received, double temperature)
        {
            long existing = current.Sum();
            double mixed = (existing * Temperature + received * temperature) / (existing + (double)received);
            data.Fluid.GetTag(ChemicalHelper.CONTAINER_TEMP_TAG).Enable().SetDouble(mixed);
            for (int i = 0; i < added.Length; i++)
                if (added[i] > 0) SetPart(i, current[i] + added[i]);
        }

        void IFluidTransferStorage.Synchronize() { }
        void IFluidTransferStorage.Save() => StorageDiskStore.Set(id, data);

        private TagState ReadTag(string key) => data.Fluid.TryGetTag(key, out var tag) ? tag : null;
        private long ReadVolumeTag(string key) => ReadTag(key)?.GetLong() ?? 0;

        private sealed class ContentView : CachedItem
        {
            private readonly DiskFluidTransferAdapter adapter;
            private readonly GameFluid sample;

            internal ContentView(DiskFluidTransferAdapter adapter, GameFluid sample)
            {
                this.adapter = adapter;
                this.sample = sample;
                CacheProperties(adapter.disk);
            }

            public override TagState GetTag(string key) => adapter.ReadTag(key)?.Clone();
            public override long LiquidVolume => sample.VolumeUL;
            public override long FreeLiquidVolume => adapter.CapacityUL - sample.VolumeUL;
            internal override long ReadLiquidAmount(string key) => adapter.ReadVolumeTag(key);
            public override bool VerifyValidity() => adapter.canAccess();
            public override ItemInstanceLease AcquireInstance() => null;
        }
    }
}
