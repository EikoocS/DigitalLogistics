using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage.Indexables;
using DigitalLogistics.Storage.Providers;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Storage
{
    internal static class InventoryLinkRegistry
    {
        internal sealed class InventoryLink
        {
            internal string Key;
            internal string Name;
            internal GameInventory Inventory;
            private InventoryItemIndexAdapter index;
            internal InventoryItemTransferAdapter Transfer;
            internal InventoryStorageProvider Provider;
            internal int References;

            internal InventoryStorageProvider GetProvider() => Provider ??= new(index = new(Inventory), Name);
            internal void OnPinChanged(GameItem item) => index?.NotifyChanged(item);
        }

        private static readonly Dictionary<GameInventory, InventoryLink> inventories = new();

        internal static void OnPinChanged(GameItem item)
        {
            if (item.parentInventory is { } inventory && inventories.TryGetValue(inventory, out var link))
                link.OnPinChanged(item);
        }

        internal static InventoryLink AcquireInventory(GameInventory inventory, GameItem owner)
        {
            if (!inventories.TryGetValue(inventory, out var link))
            {
                link = new InventoryLink
                {
                    Key = GetKey(inventory, owner),
                    Name = GetName(inventory, owner),
                    Inventory = inventory,
                    Transfer = new InventoryItemTransferAdapter(inventory)
                };
                inventories.Add(inventory, link);
            }
            link.References++;
            return link;
        }

        internal static void ReleaseInventory(InventoryLink link)
        {
            if (--link.References > 0) return;
            inventories.Remove(link.Inventory);
            link.Provider?.Dispose();
        }

        internal static void Clear()
        {
            foreach (var link in inventories.Values) link.Provider?.Dispose();
            inventories.Clear();
        }

        internal static MachineryPanel GetPanel(GameInventory inventory) =>
            (inventory as PixelElement)?.handler?.FindParentElement<MachineryPanel>();

        internal static string GetKey(GameInventory inventory, GameItem owner)
        {
            var entry = EmporiumEntry.Instance;
            foreach (var field in typeof(EmporiumEntry).GetFields())
                if (typeof(GameInventory).IsAssignableFrom(field.FieldType)
                    && ReferenceEquals(field.GetValue(entry), inventory)) return "store:" + field.Name;
            foreach (var property in typeof(EmporiumEntry).GetProperties())
                if (typeof(GameInventory).IsAssignableFrom(property.PropertyType)
                    && ReferenceEquals(property.GetValue(entry), inventory)) return "store:" + property.Name;
            owner ??= inventory.GetParentItem();
            var queue = new Queue<GraphNodeStorage>();
            var visited = new HashSet<GraphNodeStorage>();
            queue.Enqueue(owner.contentWindow);
            int index = 0;
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                if (node is GameItem || !visited.Add(node)) continue;
                if (ReferenceEquals(node, inventory)) return $"inventory:{owner.GetUniqueID()}:{index}";
                if (node is GameInventory) index++;
                foreach (var child in node.children) queue.Enqueue(child);
            }
            throw new InvalidOperationException("Inventory is not part of its owner's content window.");
        }

        internal static string GetName(GameInventory inventory, GameItem owner)
        {
            var panel = GetPanel(inventory);
            string slotName = panel?.label?.GetText();
            var tabs = (inventory as PixelElement)?.handler?.FindParentElement<MachineryTabs>();
            if (tabs != null && tabs.count > 1)
            {
                for (int i = 0; i < tabs.count; i++)
                {
                    if (!MachineryContainerUtils.Collect(tabs.GetPage(i)).Contains(inventory)) continue;
                    slotName = tabs.GetCaption(i);
                    break;
                }
            }
            if (string.IsNullOrEmpty(slotName) && panel?.role == "power")
                slotName = LocHelper.GetLocalizedMechanic("mech_evaporator_label_battery");
            string itemName = (owner ?? inventory.GetParentItem())?.GetDisplayName(preferCustomName: true)
                ?? LocHelper.GetLocalizedMechanic("type_storage");
            return string.IsNullOrEmpty(slotName) ? itemName
                : string.IsNullOrEmpty(itemName) ? slotName : $"{itemName}.{slotName}";
        }
    }
}
