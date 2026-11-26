using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item.Controller;
using UnityEngine;

namespace DigitalLogistics.Item
{
    internal sealed class StorageDrive : GameItemElement, Controllable<StorageDriveController>
    {
        internal const string SimpleId = "storage_drive_simple";
        internal const string ItemId = "storage_drive";
        internal const string ExpandedId = "storage_drive_expanded";
        private readonly Vector2[] diskSlotOffsets;
        private readonly GameInventory inventory;
        public StorageDriveController Controller { get; }

        private StorageDrive(string id, long price, int size, int columns, int rows, Vector2 firstSlot, Vector2 slotStep)
            : base(id, "Items/itematlas", "unknown")
        {
            unitValue = price;
            diskSlotOffsets = new Vector2[columns * rows];
            for (int i = 0; i < diskSlotOffsets.Length; i++)
                diskSlotOffsets[i] = firstSlot + new Vector2(i % columns * slotStep.x, i / columns * slotStep.y);
            SetSpriteAndShapeFromMod(DigitalLogistics.Instance.Manifest.ID, id)
                .SetShape(new GridShapeBuilder().SetDataFill(size, size));
            var (window, contents) = DirectoryUtils.CreateInventoryWindow(columns * AbstractDisk.SideInCells,
                rows * AbstractDisk.SideInCells);
            inventory = contents;
            SetContentWindow(window);
            name = DigitalLogistics.Localize($"item.{id}.name");
            shortDescription = DigitalLogistics.Localize($"item.{id}.desc");
            flavorText = DigitalLogistics.Localize($"item.{id}.flavor");
            SetGameItemType("STORAGE");
            EnableTag(ShipHelper.SYSTEM_TAG);
            EnableTag(ShipHelper.SYSTEM_TAG_UTILITY);
            ContainerHelper.InitContainerItem(inventory, this);
            inventory.EnableTag(HopperHelper.NO_HOPPER_INVENTORY_TAG);
            var canAdd = inventory.mayInventoryAddItemFunc;
            inventory.mayInventoryAddItemFunc = (item, target) => item is AbstractDisk or IndustryDisk && canAdd(item, target);
            mayInventoryAddItemFunc = CanPlace;
            Controller = new StorageDriveController(this, inventory);
            onSlotAddItemFunc += (_, _, _) => Controller.Connect();
            onSlotRemoveItemFunc += (_, _, _) => Controller.Disconnect();
            onLoaded += _ =>
            {
                Controller.Connect();
                Validate();
            };
            inventory.onSlotAddItemEndFunc += Controller.OnDiskInventoryChanged;
            inventory.onSlotRemoveItemEndFunc += Controller.OnDiskInventoryChanged;
            getItemSpriteModifierForItemFunc = item => ((StorageDrive)item).GetDiskOverlays();
            Validate();
        }

        internal static void RegisterVariants(ModItemDirectory directory)
        {
            // Slot origins and spacing in artwork pixels; negative Y points down.
            directory.Add(SimpleId, () => new StorageDrive(SimpleId, 250, 2, 2, 2, new(3, -14), new(14, -7)));
            directory.Add(ItemId, () => new StorageDrive(ItemId, 450, 3, 2, 4, new(10, -21), new(16, -7)));
            directory.Add(ExpandedId, () => new StorageDrive(ExpandedId, 800, 4, 4, 4, new(5, -27), new(14, -8)));
        }

        private static bool CanPlace(GameItem item, GameInventory target) => target.GetParentItem() == null;

        private List<ItemSpriteModifier> GetDiskOverlays()
        {
            var overlays = new List<ItemSpriteModifier>(diskSlotOffsets.Length * 3);
            int slot = 0;
            foreach (var disk in inventory.childItems.Where(item => item is AbstractDisk or IndustryDisk)
                         .Take(diskSlotOffsets.Length))
            {
                var offset = diskSlotOffsets[slot++];
                if (disk is AbstractDisk storageDisk) storageDisk.AddDriveOverlays(overlays, offset);
                else overlays.Add(new ItemSpriteModifier(ResolveSpriteByName("disk_overlay_item"), offset));
            }
            if (slot < diskSlotOffsets.Length)
            {
                var empty = ResolveSpriteByName("disk_overlay_null");
                for (; slot < diskSlotOffsets.Length; slot++)
                    overlays.Add(new ItemSpriteModifier(empty, diskSlotOffsets[slot]));
            }
            return overlays;
        }
    }
}
