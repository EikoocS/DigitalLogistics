using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;

namespace DigitalLogistics.Storage.Indexables
{
    internal sealed class InventoryItemIndexAdapter : Indexable<GameItem>
    {
        private readonly GameInventory inventory;
        private Action<GameItem> unitAdded;
        private Action<GameItem> unitRemoved;
        private Action<GameItem> unitChanged;

        internal InventoryItemIndexAdapter(GameInventory inventory) => this.inventory = inventory;
        internal bool Available => !ItemAccess.IsBlocked(inventory.GetParentItem());

        public event Action<GameItem> UnitAdded
        {
            add
            {
                bool subscribed = unitAdded != null;
                unitAdded += value;
                if (!subscribed && unitAdded != null) inventory.onSlotAddItemEndFunc += OnAdded;
            }
            remove
            {
                unitAdded -= value;
                if (unitAdded == null) inventory.onSlotAddItemEndFunc -= OnAdded;
            }
        }

        public event Action<GameItem> UnitChanged
        {
            add
            {
                if (unitChanged == null)
                {
                    inventory.onToggleSlotItemFunc += OnChanged;
                    inventory.onSlotChangeAmountItemFunc += OnChanged;
                }
                unitChanged += value;
            }
            remove
            {
                unitChanged -= value;
                if (unitChanged == null)
                {
                    inventory.onToggleSlotItemFunc -= OnChanged;
                    inventory.onSlotChangeAmountItemFunc -= OnChanged;
                }
            }
        }

        public event Action<GameItem> UnitRemoved
        {
            add
            {
                bool subscribed = unitRemoved != null;
                unitRemoved += value;
                if (!subscribed && unitRemoved != null) inventory.onSlotRemoveItemEndFunc += OnRemoved;
            }
            remove
            {
                unitRemoved -= value;
                if (unitRemoved == null) inventory.onSlotRemoveItemEndFunc -= OnRemoved;
            }
        }

        public IEnumerable<GameItem> Enumerate() => inventory.childItems.Where(Includes).ToArray();
        public bool Contains(int id) => inventory.childItems.Any(item => item.uniqueId == id && Includes(item));

        private bool Includes(GameItem item) =>
            item.parentInventory == inventory && item.unitCount > 0 && !ItemPinHelper.IsPinned(item);

        internal void NotifyChanged(GameItem item)
        {
            if (Includes(item)) unitChanged?.Invoke(item);
            else unitRemoved?.Invoke(item);
        }

        private void OnChanged(GameItem item, GameInventory _, SlotMarker __) => NotifyChanged(item);
        private void OnAdded(GameItem item, GameInventory _, SlotMarker __)
        {
            if (Includes(item)) unitAdded?.Invoke(item);
        }
        private void OnRemoved(GameItem item, GameInventory _, SlotMarker __) => unitRemoved?.Invoke(item);
    }
}
