using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class InventoryItemTransferAdapter : ItemTransferable
    {
        private readonly GameInventory inventory;
        internal bool Available => !ItemAccess.IsBlocked(inventory.GetParentItem());

        internal InventoryItemTransferAdapter(GameInventory inventory) => this.inventory = inventory;

        public bool CanProvide(TransferExpression<GameItem> expression) => Find(expression) != null;

        public IEnumerable<Func<TransferOffer<GameItem>>> Provide(TransferExpression<GameItem> expression)
        {
            if (!Available) yield break;
            foreach (var item in inventory.childItems.ToArray())
                yield return () => CanProvide(item, expression)
                    ? ItemTransferOffer.ForPhysical(item)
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
            var slot = FindInputSlot(inventory, offer.Value, amount);
            return TransferReceipt.Moved(itemOffer.TryPlace(slot, amount));
        }

        private bool CanProvide(GameItem item) => Available && item.parentInventory == inventory
            && !ItemAccess.IsBlocked(item) && ItemTransferable.CanMove(item);

        private bool CanProvide(GameItem item, TransferExpression<GameItem> expression) =>
            expression.CanMatch && expression.Allows((inventory, item)) && expression.MatchesIdentifier(() => item.identifier)
                && CanProvide(item)
                && expression.MatchesItem(() => new PhysicalItem(item)) && expression.MatchesValue(() => item);

        private static SlotMarker FindInputSlot(GameInventory inventory, GameItem item, int amount)
        {
            if (!inventory.childItems.Any(ItemPinHelper.IsPinned))
                MachineFeedDispenser.FlushPendingAutoBlend(inventory);
            if (!inventory.MayHaveValidInventorySlot(item)) return null;

            foreach (var target in inventory.childItems)
            {
                if (ItemPinHelper.IsPinned(target)) continue;
                var slot = target.GetStackSlot(item);
                if (slot?.numTransfer > 0) return slot;
            }

            var (width, height) = inventory switch
            {
                GameGridInventory grid => (grid.inventoryShape.width, grid.inventoryShape.height),
                GameGridScrollableInventory grid => (grid.width, grid.height),
                _ => (1, 1)
            };
            var shape = new GridShapeBuilder(item.modifiedShape);
            for (int flip = 0; flip < 2; flip++)
                for (int rotation = 0; rotation < 4; rotation++)
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                        {
                            shape.SetTransform(x, y, flip != 0, 4 - rotation);
                            var slot = inventory.TryInventorySlot(item, amount, shape);
                            if (slot.numTransfer > 0 && !ItemPinHelper.IsPinned(slot.targetItem)) return slot;
                        }
            return null;
        }

        private GameItem Find(TransferExpression<GameItem> expression) => Available
            ? inventory.childItems.FirstOrDefault(item => CanProvide(item, expression)) : null;
    }
}
