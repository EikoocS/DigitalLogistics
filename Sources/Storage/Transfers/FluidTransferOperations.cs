using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal interface IFluidTransferStorage
    {
        object Identity { get; }
        bool Available { get; }
        long CapacityUL { get; }
        double Temperature { get; }
        GameItem PhysicalContainer { get; }
        CachedItem ReadContent(GameFluid sample);
        long[] ReadParts();
        void SetPart(int index, long volumeUL);
        void AddParts(long[] current, int[] added, int received, double temperature);
        void Synchronize();
        void Save();
    }

    internal sealed class FluidTransferOperations
    {
        private readonly IFluidTransferStorage storage;

        internal FluidTransferOperations(IFluidTransferStorage storage) => this.storage = storage;

        internal bool CanProvide(TransferExpression<GameFluid> expression) => Find(expression) != null;

        internal IEnumerable<Func<TransferOffer<GameFluid>>> Provide(TransferExpression<GameFluid> expression)
        {
            yield return () => Find(expression) is { } sample ? new FluidOffer(this, sample) : null;
        }

        internal bool CanAccept(TransferOffer<GameFluid> offer) => storage.Available
            && !Equals(offer.Origin.Storage, storage.Identity) && offer.Available > 0
            && storage.ReadParts().Sum() < storage.CapacityUL;

        internal TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max)
        {
            if (!storage.Available || Equals(offer.Origin.Storage, storage.Identity)) return default;
            var current = storage.ReadParts();
            long currentVolume = current.Sum();
            long transferable = Math.Min(offer.Available, storage.CapacityUL - currentVolume);
            long amount = Math.Min(transferable, max ?? long.MaxValue);
            if (amount <= 0) return default;
            // Vanilla filtering and temperature APIs take Int32 volumes.
            int limit = (int)Math.Min(amount, int.MaxValue);
            var fluid = offer.Value;
            var fluidOffer = offer as FluidOffer;
            var source = fluidOffer?.PhysicalSource;
            var target = storage.PhysicalContainer;
            if (source != null && target != null && amount == transferable)
            {
                WaterHelper.TransferLiquid(source, target);
                source.SyncModifiedState();
                storage.Synchronize();
                fluidOffer.MarkWithdrawn();
                return new TransferReceipt(fluid.VolumeUL - WaterHelper.GetTotalVolume(source),
                    WaterHelper.GetTotalVolume(target) - currentVolume);
            }

            var parts = fluid is FluidSample sample ? sample.Parts : fluid.PartsUL.ToArray();
            var removed = FluidTransferable.SplitProportionally(parts, fluid.VolumeUL, limit);
            int consumed = removed.Sum();
            if (consumed <= 0) return default;

            var filter = target == null ? null : WaterHelper.GetFilterItem(target);
            bool wasEmpty = target != null && WaterHelper.IsEmpty(target);
            var added = filter == null ? removed : (int[])removed.Clone();
            if (filter != null)
                for (int i = 0; i < added.Length; i++)
                    added[i] = WaterHelper.HandleFilter(Liquid.Liquids[i].identifier, added[i], source, filter);

            int received = added.Sum();
            if (received > 0)
            {
                storage.AddParts(current, added, received, fluid.Temperature);
                storage.Synchronize();
                storage.Save();
            }
            if (fluidOffer != null)
                fluidOffer.StageWithdrawal(removed, target == null ? null : () => RefreshTarget(target, source, wasEmpty));
            else if (target != null)
                RefreshTarget(target, source, wasEmpty);
            return new TransferReceipt(consumed, received);
        }

        internal static bool Matches(TransferOffer<GameFluid> offer, TransferExpression<GameFluid> expression) =>
            expression.MatchesItem(offer is FluidOffer fluid ? fluid.ReadContent : null)
            && expression.MatchesValue(() => offer.Value);

        private FluidSample Find(TransferExpression<GameFluid> expression)
        {
            if (!storage.Available || !expression.Allows((storage.Identity, storage.Identity))) return null;
            var sample = new FluidSample(storage.ReadParts(), storage.Temperature);
            return sample.VolumeUL > 0 && expression.MatchesItem(() => storage.ReadContent(sample))
                && expression.MatchesValue(() => sample) ? sample : null;
        }

        private void Remove(FluidSample sample, int amount, Withdrawal withdrawal)
        {
            var removed = withdrawal.Parts ?? FluidTransferable.SplitProportionally(sample.Parts, sample.VolumeUL, amount);
            for (int i = 0; i < removed.Length; i++)
                if (removed[i] > 0) storage.SetPart(i, sample.Parts[i] - removed[i]);
            storage.Synchronize();
            withdrawal.RefreshTarget?.Invoke();
            if (storage.PhysicalContainer is { } container) WaterFeatureHelper.OnLiquidContainerPourOutOf(container);
            storage.Save();
        }

        private static void RefreshTarget(GameItem target, GameItem source, bool wasEmpty)
        {
            if (source != null) WaterFeatureHelper.OnLiquidContainerPourInto(target, source, wasEmpty);
            else if (!target.IsTag("WINE_CONTAINER_TAG")) WaterFeatureHelper.OnLiquidChanged(target, exposeFeature: false);
        }

        private sealed class FluidSample : GameFluid
        {
            internal long[] Parts { get; }
            public IReadOnlyList<long> PartsUL { get; }
            public long VolumeUL { get; }
            public double Temperature { get; }

            internal FluidSample(long[] parts, double temperature) =>
                (Parts, PartsUL, VolumeUL, Temperature) = (parts, Array.AsReadOnly(parts), parts.Sum(), temperature);
        }

        private sealed class FluidOffer : TransferOffer<GameFluid>
        {
            private readonly IFluidTransferStorage storage;
            private readonly FluidSample sample;
            private readonly Withdrawal withdrawal;

            internal GameItem PhysicalSource => storage.PhysicalContainer;
            internal CachedItem ReadContent() => storage.ReadContent(sample);

            internal FluidOffer(FluidTransferOperations source, FluidSample sample)
                : this(source, sample, new Withdrawal()) { }

            private FluidOffer(FluidTransferOperations source, FluidSample sample, Withdrawal withdrawal)
                : base((source.storage.Identity, source.storage.Identity),
                    () => source.storage.Available ? sample.VolumeUL : 0,
                    () => sample, receipt =>
                    {
                        if (receipt.Consumed > 0 && !withdrawal.AlreadyWithdrawn)
                            source.Remove(sample, (int)receipt.Consumed, withdrawal);
                    }) => (storage, this.sample, this.withdrawal) = (source.storage, sample, withdrawal);

            internal void MarkWithdrawn() => withdrawal.AlreadyWithdrawn = true;

            internal void StageWithdrawal(int[] parts, Action refreshTarget) =>
                (withdrawal.Parts, withdrawal.RefreshTarget) = (parts, refreshTarget);
        }

        private sealed class Withdrawal
        {
            internal bool AlreadyWithdrawn;
            internal int[] Parts;
            internal Action RefreshTarget;
        }
    }
}
