using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Transfers;
using Newtonsoft.Json;
using UnityEngine;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class FluidDiskData : DiskPartitionData, FluidTransferable, IFluidTransferStorage
    {
        private TagSystem fluid = new();
        private readonly FluidTransferOperations transfer;

        internal FluidDiskData() => transfer = new(this);

        [JsonProperty("fluid")]
        private string EncodedFluid
        {
            get => JsonUtility.ToJson(new SaveItemNode { itemState = fluid });
            set => fluid = JsonUtility.FromJson<SaveItemNode>(value).itemState;
        }

        internal long VolumeUL => Liquid.Liquids.Sum(liquid => ReadVolume(liquid.currentPart));
        internal long CapacityUL
        {
            get => ReadVolume(WaterHelper.LIQUID_CONTAINER_CAPACITY);
            set => fluid.GetTag(WaterHelper.LIQUID_CONTAINER_CAPACITY).Enable().SetLong(value);
        }
        internal double Temperature
        {
            get => ReadTag(ChemicalHelper.CONTAINER_TEMP_TAG)?.GetDouble() ?? 0;
            set => fluid.GetTag(ChemicalHelper.CONTAINER_TEMP_TAG).Enable().SetDouble(value);
        }

        internal TagState ReadTag(string key) => fluid.TryGetTag(key, out var value) ? value.Clone() : null;
        internal long ReadVolume(string key) => fluid.TryGetTag(key, out var tag) ? tag.GetLong() : 0;
        internal long[] ReadParts() => Liquid.Liquids.Select(liquid => ReadVolume(liquid.currentPart)).ToArray();
        internal void SetPart(int index, long volumeUL) =>
            fluid.GetTag(Liquid.Liquids[index].currentPart).Enable().SetLong(volumeUL);

        public bool CanProvide(TransferExpression<GameFluid> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameFluid> offer) => transfer.CanAccept(offer);
        public IEnumerable<Func<TransferOffer<GameFluid>>> Provide(TransferExpression<GameFluid> expression) =>
            transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max = null) => transfer.Accept(offer, max);

        object IFluidTransferStorage.Identity => this;
        bool IFluidTransferStorage.Available => Available;
        long IFluidTransferStorage.CapacityUL => CapacityUL;
        double IFluidTransferStorage.Temperature => Temperature;
        GameItem IFluidTransferStorage.PhysicalContainer => null;

        CachedItem IFluidTransferStorage.ReadContent(GameFluid sample) => new ContentView(this, AccessibleOwner, sample);
        long[] IFluidTransferStorage.ReadParts() => ReadParts();
        void IFluidTransferStorage.SetPart(int index, long volumeUL) => SetPart(index, volumeUL);

        void IFluidTransferStorage.AddParts(long[] current, int[] added, int received, double temperature)
        {
            long existing = current.Sum();
            Temperature = (existing * Temperature + received * temperature) / (existing + (double)received);
            for (int i = 0; i < added.Length; i++)
                if (added[i] > 0) SetPart(i, current[i] + added[i]);
        }

        void IFluidTransferStorage.Synchronize() { }
        void IFluidTransferStorage.Save() => SaveChanges();

        private sealed class ContentView : CachedItem
        {
            private readonly FluidDiskData partition;
            private readonly GameFluid sample;

            internal ContentView(FluidDiskData partition, GameItem owner, GameFluid sample)
            {
                this.partition = partition;
                this.sample = sample;
                CacheProperties(owner);
            }

            public override TagState GetTag(string key) => partition.ReadTag(key);
            public override long LiquidVolume => sample.VolumeUL;
            public override long FreeLiquidVolume => partition.CapacityUL - sample.VolumeUL;
            internal override long ReadLiquidAmount(string key) => partition.ReadVolume(key);
            public override bool VerifyValidity() => partition.Available;
            public override ItemInstanceLease AcquireInstance() => null;
        }
    }
}
