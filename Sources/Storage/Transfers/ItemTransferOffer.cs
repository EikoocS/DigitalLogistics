using System;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal class ItemTransferOffer : TransferOffer<GameItem>
    {
        private readonly Lazy<ItemInstanceLease> lease;
        protected virtual string Identifier => Value.identifier;

        internal ItemTransferOffer((object Storage, object Candidate) origin, Func<long> available,
            Func<ItemInstanceLease> open, Action<long> commit = null)
            : this(origin, available, new Lazy<ItemInstanceLease>(open), commit) { }

        private ItemTransferOffer((object Storage, object Candidate) origin, Func<long> available,
            Lazy<ItemInstanceLease> lease, Action<long> commit)
            : base(origin, available, () => lease.Value.Item, result =>
            {
                try { if (result.Consumed > 0) commit?.Invoke(result.Consumed); }
                finally { if (lease.IsValueCreated) lease.Value.Dispose(); }
            }) => this.lease = lease;

        internal static ItemTransferOffer ForPhysical(GameItem item)
        {
            var inventory = item.parentInventory;
            return new ItemTransferOffer((inventory, item), Available, () => new ItemInstanceLease(item));

            long Available() => item.parentInventory == inventory && ItemTransferable.CanMove(item)
                && !ItemAccess.IsBlocked(item) ? item.MaxNumRemove() : 0;
        }

        internal int TryPlace(SlotMarker slot, int amount)
        {
            if (slot == null) return 0;
            var item = Value;
            amount = Math.Min(amount, Math.Min(slot.numTransfer, item.MaxNumRemove()));
            return amount > 0 ? Place(slot, amount, lease.Value) : 0;
        }

        protected virtual int Place(SlotMarker slot, int amount, ItemInstanceLease instance)
        {
            if (instance.OwnsInstance) instance.Item.unitCount = amount;
            int moved = slot.TryAcceptOnce(amount);
            if (moved > 0 && slot.targetItem == null) instance.Detach();
            return moved;
        }

        internal bool Consume(int amount) => lease.Value.OwnsInstance || GameItemTransfer.Remove(Value, amount);

        internal static bool Matches(TransferOffer<GameItem> offer, TransferExpression<GameItem> expression) =>
            offer is ItemTransferOffer item && item.Matches(expression);

        internal int GetAmount(long? max) =>
            (int)Math.Clamp(Math.Min(Available, max ?? long.MaxValue), 0, int.MaxValue);

        internal bool Matches(TransferExpression<GameItem> expression) =>
            expression.CanMatch && expression.MatchesIdentifier(() => Identifier)
                && expression.MatchesItem(() => new PhysicalItem(Value)) && expression.MatchesValue(() => Value);
    }
}
