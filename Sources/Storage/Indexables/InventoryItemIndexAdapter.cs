using System;
using System.Collections.Generic;
using System.Linq;

namespace DigitalLogistics.Storage.Indexables
{
    internal sealed class InventoryItemIndexAdapter : Indexable<GameItem>
    {
        private readonly GameInventory inventory;
        private Action<GameItem> unitAdded;
        private Action<GameItem> unitRemoved;

        internal InventoryItemIndexAdapter(GameInventory inventory) => this.inventory = inventory;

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

        public IEnumerable<GameItem> Enumerate() => inventory.childItems.ToArray();
        public bool Contains(int id) => inventory.childItems.Any(item => item.uniqueId == id);

        private void OnAdded(GameItem item, GameInventory _, SlotMarker __) => unitAdded?.Invoke(item);
        private void OnRemoved(GameItem item, GameInventory _, SlotMarker __) => unitRemoved?.Invoke(item);
    }
}
