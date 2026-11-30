using System;
using System.Collections.Generic;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class ContainerFluidTransferAdapter : FluidTransferable, IFluidTransferStorage
    {
        private readonly GameItem container;
        private readonly FluidTransferOperations transfer;

        internal ContainerFluidTransferAdapter(GameItem container)
        {
            this.container = container;
            transfer = new(this);
        }

        public bool CanProvide(TransferExpression<GameFluid> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameFluid> offer) => transfer.CanAccept(offer);
        public IEnumerable<Func<TransferOffer<GameFluid>>> Provide(TransferExpression<GameFluid> expression) =>
            transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max = null) => transfer.Accept(offer, max);

        object IFluidTransferStorage.Identity => container;
        bool IFluidTransferStorage.Available => container is GameItemElement element && !element.IsDestroyed()
            && container.unitCount > 0 && container.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)
            && !ItemAccess.IsPinnedOrBlocked(container);
        long IFluidTransferStorage.CapacityUL => container.ReadTagInt(WaterHelper.LIQUID_CONTAINER_CAPACITY);
        double IFluidTransferStorage.Temperature => container.ReadTagDouble(ChemicalHelper.CONTAINER_TEMP_TAG);
        GameItem IFluidTransferStorage.PhysicalContainer => container;

        CachedItem IFluidTransferStorage.ReadContent(GameFluid sample) => new PhysicalItem(container);
        long[] IFluidTransferStorage.ReadParts() => Array.ConvertAll(WaterHelper.GetLiquidParts(container), part => (long)part);
        void IFluidTransferStorage.SetPart(int index, long volumeUL) => SetPart(index, volumeUL);

        private void SetPart(int index, long volumeUL) => container.ModifyTag(
            Liquid.Liquids[index].currentPart, tag => tag.Enable().SetInt((int)volumeUL), skipValidate: true);

        void IFluidTransferStorage.AddParts(long[] current, int[] added, int received, double temperature)
        {
            for (int i = 0; i < added.Length; i++)
            {
                if (added[i] <= 0) continue;
                ChemicalHelper.HandleReceiveLiquidTemp(container, added[i], temperature);
                SetPart(i, current[i] + added[i]);
            }
        }

        void IFluidTransferStorage.Synchronize() => container.SyncModifiedState();
        void IFluidTransferStorage.Save() { }
    }
}
