using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class DiskFluidTransferAdapter : FluidTransferable, IFluidTransferStorage
    {
        private readonly Guid id;
        private readonly FluidDiskData data;
        private readonly FluidDisk disk;
        private readonly Func<bool> canAccess;
        private readonly FluidTransferOperations transfer;

        internal DiskFluidTransferAdapter(Guid id, FluidDiskData data, FluidDisk disk, Func<bool> canAccess)
        {
            (this.id, this.data, this.disk, this.canAccess) = (id, data, disk, canAccess);
            transfer = new(this);
        }

        public bool CanProvide(TransferExpression<GameFluid> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameFluid> offer) => transfer.CanAccept(offer);
        public IEnumerable<Func<TransferOffer<GameFluid>>> Provide(TransferExpression<GameFluid> expression) =>
            transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max = null) => transfer.Accept(offer, max);

        object IFluidTransferStorage.Identity => id;
        bool IFluidTransferStorage.Available => canAccess();
        long IFluidTransferStorage.CapacityUL => CapacityUL;
        double IFluidTransferStorage.Temperature => Temperature;
        GameItem IFluidTransferStorage.PhysicalContainer => null;

        private long CapacityUL => data.CapacityUL;
        private double Temperature => data.Temperature;

        CachedItem IFluidTransferStorage.ReadContent(GameFluid sample) => new ContentView(this, sample);
        long[] IFluidTransferStorage.ReadParts() => data.ReadParts();
        void IFluidTransferStorage.SetPart(int index, long volumeUL) => data.SetPart(index, volumeUL);

        void IFluidTransferStorage.AddParts(long[] current, int[] added, int received, double temperature)
        {
            data.ReceiveTemperature(current.Sum(), received, temperature);
            for (int i = 0; i < added.Length; i++)
                if (added[i] > 0) data.SetPart(i, current[i] + added[i]);
        }

        void IFluidTransferStorage.Synchronize() { }
        void IFluidTransferStorage.Save() => DiskStore.SetPartition(id, data);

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

            public override TagState GetTag(string key) => adapter.data.ReadTag(key);
            public override long LiquidVolume => sample.VolumeUL;
            public override long FreeLiquidVolume => adapter.CapacityUL - sample.VolumeUL;
            internal override long ReadLiquidAmount(string key) => adapter.data.ReadVolume(key);
            public override bool VerifyValidity() => adapter.canAccess();
            public override ItemInstanceLease AcquireInstance() => null;
        }
    }
}
