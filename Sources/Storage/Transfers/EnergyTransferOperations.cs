using System;
using System.Collections.Generic;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal interface IEnergyTransferStorage
    {
        object Identity { get; }
        long AvailableEnergy { get; }
        long FreeCapacity { get; }
        Func<CachedItem> ReadItem { get; }
        long Charge(long amount);
        void Discharge(long amount);
    }

    internal sealed class EnergyTransferOperations
    {
        private readonly IEnergyTransferStorage storage;

        internal EnergyTransferOperations(IEnergyTransferStorage storage) => this.storage = storage;

        internal bool CanProvide(TransferExpression<GameEnergy> expression) => Find(expression) != null;

        internal IEnumerable<Func<TransferOffer<GameEnergy>>> Provide(TransferExpression<GameEnergy> expression)
        {
            yield return () =>
            {
                var sample = Find(expression);
                return sample == null ? null : new TransferOffer<GameEnergy>((storage.Identity, storage.Identity),
                    () => Math.Min(sample.EnergyKJ, storage.AvailableEnergy), () => sample, receipt =>
                    {
                        if (receipt.Consumed > 0) storage.Discharge(receipt.Consumed);
                    });
            };
        }

        internal bool CanAccept(TransferOffer<GameEnergy> offer) =>
            !Equals(offer.Origin.Storage, storage.Identity) && offer.Available > 0 && storage.FreeCapacity > 0;

        internal TransferReceipt Accept(TransferOffer<GameEnergy> offer, long? max)
        {
            if (Equals(offer.Origin.Storage, storage.Identity)) return default;
            long amount = Math.Min(Math.Min(offer.Available, storage.FreeCapacity), max ?? long.MaxValue);
            return amount > 0 ? TransferReceipt.Moved(storage.Charge(amount)) : default;
        }

        private EnergySample Find(TransferExpression<GameEnergy> expression)
        {
            if (!expression.Allows((storage.Identity, storage.Identity))) return null;
            long available = storage.AvailableEnergy;
            if (available <= 0 || !expression.MatchesItem(storage.ReadItem)) return null;
            var sample = new EnergySample(available);
            return expression.MatchesValue(() => sample) ? sample : null;
        }

        private sealed class EnergySample : GameEnergy
        {
            public long EnergyKJ { get; }
            internal EnergySample(long energyKJ) => EnergyKJ = energyKJ;
        }
    }

    internal sealed class BatteryEnergyTransferAdapter : EnergyTransferable, IEnergyTransferStorage
    {
        private readonly GameItem battery;
        private readonly EnergyTransferOperations transfer;
        private bool Available => battery is GameItemElement element && !element.IsDestroyed()
            && battery.unitCount == 1 && PowerHelper.IsAvailableEnergyFromItem(battery)
            && !ItemAccess.IsPinnedOrBlocked(battery);
        private int Stored => battery.ReadTagInt(PowerHelper.POWER_SOURCE_ITEM_ENERGY);

        internal BatteryEnergyTransferAdapter(GameItem battery)
        {
            this.battery = battery;
            transfer = new(this);
        }

        public bool CanProvide(TransferExpression<GameEnergy> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameEnergy> offer) => transfer.CanAccept(offer);
        public IEnumerable<Func<TransferOffer<GameEnergy>>> Provide(TransferExpression<GameEnergy> expression) =>
            transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameEnergy> offer, long? max = null) => transfer.Accept(offer, max);

        object IEnergyTransferStorage.Identity => battery;
        long IEnergyTransferStorage.AvailableEnergy => Available
            ? PowerHelper.GetAvailableEnergyFromItem(battery, useBandwidth: false) : 0;
        long IEnergyTransferStorage.FreeCapacity => Available && !PowerHelper.IsDisposablePowerSource(battery)
            && !CurrentConverterHelper.IsCurrentConverter(battery) && !HypertechBatteryHelper.IsHypertechBattery(battery)
                ? battery.ReadTagInt(PowerHelper.POWER_SOURCE_ITEM_MAX_ENERGY) - (long)Stored : 0;
        Func<CachedItem> IEnergyTransferStorage.ReadItem => () => new PhysicalItem(battery);

        long IEnergyTransferStorage.Charge(long amount)
        {
            int before = Stored;
            PowerHelper.ChargeBattery(battery, (int)amount);
            return Stored - (long)before;
        }

        void IEnergyTransferStorage.Discharge(long amount)
        {
            if (PowerHelper.TryRemoveEnergy(battery, (int)amount, useBandwidth: false) > 0)
                PowerHelper.UpdateEnergyCreditSprite(battery);
        }
    }

    internal sealed class EnergyBufferTransferAdapter : EnergyTransferable, IEnergyTransferStorage
    {
        private readonly long capacity;
        private readonly EnergyTransferOperations transfer;
        internal long StoredEnergyKJ { get; private set; }

        internal EnergyBufferTransferAdapter(long capacityKJ, long storedEnergyKJ = 0)
        {
            capacity = capacityKJ;
            StoredEnergyKJ = Math.Clamp(storedEnergyKJ, 0, capacity);
            transfer = new(this);
        }

        public bool CanProvide(TransferExpression<GameEnergy> expression) => transfer.CanProvide(expression);
        public bool CanAccept(TransferOffer<GameEnergy> offer) => transfer.CanAccept(offer);
        public IEnumerable<Func<TransferOffer<GameEnergy>>> Provide(TransferExpression<GameEnergy> expression) =>
            transfer.Provide(expression);
        public TransferReceipt Accept(TransferOffer<GameEnergy> offer, long? max = null) => transfer.Accept(offer, max);

        object IEnergyTransferStorage.Identity => this;
        long IEnergyTransferStorage.AvailableEnergy => StoredEnergyKJ;
        long IEnergyTransferStorage.FreeCapacity => capacity - StoredEnergyKJ;
        Func<CachedItem> IEnergyTransferStorage.ReadItem => null;

        long IEnergyTransferStorage.Charge(long amount)
        {
            StoredEnergyKJ += amount;
            return amount;
        }

        void IEnergyTransferStorage.Discharge(long amount) => StoredEnergyKJ -= amount;
    }
}
