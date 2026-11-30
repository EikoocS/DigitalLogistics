using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class InventoryItemTransferAdapter : ItemTransferable
    {
        private readonly GameInventory inventory;
        private bool Available => !ItemAccess.IsBlocked(inventory.GetParentItem());

        internal InventoryItemTransferAdapter(GameInventory inventory) => this.inventory = inventory;

        public bool CanProvide(TransferExpression<GameItem> expression) => Find(expression) != null;

        public IEnumerable<Func<TransferOffer<GameItem>>> Provide(TransferExpression<GameItem> expression)
        {
            if (!Available) yield break;
            foreach (var item in inventory.childItems.ToArray())
                yield return () => CanProvide(item, expression)
                    ? new ItemTransferOffer((inventory, item), () => CanProvide(item) ? item.MaxNumRemove() : 0,
                        () => new ItemInstanceLease(item))
                    : null;
        }

        public bool CanAccept(TransferOffer<GameItem> offer) => Available && offer.Available > 0
            && !Equals(offer.Origin.Storage, inventory)
            && (offer is DiskItemOffer || inventory.MayHaveValidInventorySlot(offer.Value));

        public TransferReceipt Accept(TransferOffer<GameItem> offer, long? max = null)
        {
            if (!Available || Equals(offer.Origin.Storage, inventory) || offer is not ItemTransferOffer itemOffer)
                return default;
            int amount = itemOffer.GetAmount(max);
            if (amount <= 0 || !ItemTransferable.CanMove(offer.Value)) return default;
            var slot = InventoryStorageProvider.FindInputSlot(inventory, offer.Value, amount);
            return TransferReceipt.Moved(itemOffer.Output.TryPlace(slot, amount));
        }

        private bool CanProvide(GameItem item) => Available && item.parentInventory == inventory
            && !ItemAccess.IsBlocked(item) && ItemTransferable.CanMove(item);

        private bool CanProvide(GameItem item, TransferExpression<GameItem> expression) =>
            expression.Allows((inventory, item)) && CanProvide(item)
                && expression.MatchesItem(() => new PhysicalItem(item)) && expression.MatchesValue(() => item);

        private GameItem Find(TransferExpression<GameItem> expression) => Available
            ? inventory.childItems.FirstOrDefault(item => CanProvide(item, expression)) : null;
    }
}
