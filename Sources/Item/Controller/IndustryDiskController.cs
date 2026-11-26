using System;
using System.Collections.Generic;
using DigitalLogistics.Patch;
using DigitalLogistics.Storage.Disks;
using DigitalLogistics.UI;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class IndustryDiskController : Controller<IndustryDisk>
    {
        internal const int MaxSide = 20;
        private const int InitialSide = 6;
        private const int IngotBasePrice = 50;
        private const string DiskIdTag = "DIGITAL_LOGISTICS_INDUSTRY_DISK_UUID_STRING";
        private const string ColumnsTag = "DIGITAL_LOGISTICS_INDUSTRY_COLUMNS";
        private const string RowsTag = "DIGITAL_LOGISTICS_INDUSTRY_ROWS";

        private IndustryAreaUI ui;
        public IndustryDisk Item { get; }
        internal Guid? DiskId => Item.state.dict.TryGetValue(DiskIdTag, out var tag)
            && Guid.TryParse(tag.GetString(), out var id) ? id : null;
        internal bool IsMaterialized => ui != null;
        internal int Columns => ui.Area.inventoryShape.width;
        internal int Rows => ui.Area.inventoryShape.height;
        internal bool CanOpen => IsMaterialized
            && Item.parentInventory?.GetParentItem() is StorageDrive drive && drive.Controller.IsMounted(Item);

        internal IndustryDiskController(IndustryDisk item) => Item = item;

        internal List<GraphNodeStorage> GetAreaChildren() =>
            StorageTreeEncoding.Active && !IndustryDiskStore.IncludesContents(Item) ? new()
                : new() { ui.AreaWindow, ui.UpgradeWindow };

        internal void RestoreCreatedArea()
        {
            if (IndustryDiskStore.TakeRestoringDisk() is { } source)
                AttachArea(CreateArea(source.Controller.ReadSide(ColumnsTag), source.Controller.ReadSide(RowsTag)));
        }

        private IndustryAreaUI CreateArea(int columns, int rows)
        {
            var area = new GameGridInventory(columns, rows).SetMachineryStyle();
            area.mayInventoryAddItemFunc = (item, inventory) => GeneralHelper.IsItemOwned(item)
                && inventory.GetParentItem() is IndustryDisk owner && GeneralHelper.IsItemOwned(owner)
                && !item.IsTag(ContainerHelper.BACKPACK_TAG)
                && (!item.IsTag("STORAGE") || ContainerHelper.IsNestingAllowed(item, owner));

            var upgradeSlot = new GameSlotInventory().SetMachineryStyle();
            upgradeSlot.EnableTag(HopperHelper.NO_HOPPER_INVENTORY_TAG);
            upgradeSlot.mayInventoryAddItemFunc = (item, inventory) => item.identifier == IndustryDisk.IngotId
                && GeneralHelper.IsItemOwned(item) && GeneralHelper.IsItemOwned(inventory.GetParentItem());
            return new IndustryAreaUI(Item, area, upgradeSlot);
        }

        private void AttachArea(IndustryAreaUI area)
        {
            ui = area;
            ui.Bind(Item);
            Item.SetContentWindow(ui.AreaWindow);
            ui.UpgradeWindow.AddParent(Item);
        }

        internal void TakeArea(IndustryDisk carrier)
        {
            var area = carrier.Controller.ui;
            carrier.SetContentWindow(null);
            area.UpgradeWindow.RemoveParent(carrier);
            carrier.Controller.ui = null;
            AttachArea(area);
        }

        internal Guid GetOrCreateDiskId()
        {
            if (DiskId is Guid id) return id;
            id = Guid.NewGuid();
            Item.ModifyTag(DiskIdTag, tag => tag.Enable().SetString(id.ToString("D")), skipValidate: true);
            return id;
        }

        internal void Mount()
        {
            if (IsMaterialized) return;
            try
            {
                if (!IndustryDiskStore.Restore(Item))
                    AttachArea(CreateArea(ReadSide(ColumnsTag), ReadSide(RowsTag)));
            }
            catch (Exception error)
            {
                if (IsMaterialized) DisposeArea();
                DigitalLogistics.Instance.Log.Error($"Failed to mount industry disk {DiskId}: {error}");
            }
        }

        internal void Unmount(bool save)
        {
            if (!IsMaterialized) return;
            if (save)
            {
                IndustryDiskStore.Save(Item);
                foreach (var hopper in GraphUtils.FindAllChildrenType<AbstractHopper>(Item))
                    hopper.Controller.Configuration.Save(hopper);
            }
            DisposeArea();
        }

        internal void OpenArea()
        {
            if (CanOpen) ui.Open();
        }

        internal static string RequiredPurity(int nextSize) => nextSize switch
        {
            <= 8 => IngotPurityHelper.INGOT_PURITY_FAIR,
            <= 11 => IngotPurityHelper.INGOT_PURITY_HIGH,
            <= 13 => IngotPurityHelper.INGOT_PURITY_VERY_HIGH,
            _ => IngotPurityHelper.INGOT_PURITY_PERFECT
        };

        private static double RequiredIngotValue(int side)
        {
            double total = 0;
            for (int size = InitialSide + 1; size <= side; size++)
                total += IngotBasePrice * (1 + IngotPurityHelper.ingotPurities[RequiredPurity(size)].ValueMod / 100d);
            return total;
        }

        internal void RefreshValue()
        {
            double materialValue = RequiredIngotValue(ReadSide(ColumnsTag)) + RequiredIngotValue(ReadSide(RowsTag));
            Item.unitValue = IndustryDisk.BasePrice + (long)Math.Round(materialValue * 0.5, MidpointRounding.AwayFromZero);
        }

        internal bool CanExpand(bool row)
        {
            if (!CanOpen) return false;
            int nextSize = (row ? Rows : Columns) + 1;
            var ingot = ui.UpgradeSlot.childItem;
            return nextSize <= MaxSide && ingot != null && ingot.unitCount > 0
                && IngotPurityHelper.ingotPurities.TryGetValue(IngotPurityHelper.GetPurity(ingot), out var purity)
                && purity.PurityLevel >= IngotPurityHelper.ingotPurities[RequiredPurity(nextSize)].PurityLevel;
        }

        internal void TryExpand(bool row)
        {
            if (!CanExpand(row)) return;
            var ingot = ui.UpgradeSlot.childItem;
            if (ingot.unitCount == 1) ingot.Destroy();
            else ingot.SetUnitCount(ingot.unitCount - 1);

            int columns = Columns + (row ? 0 : 1);
            int rows = Rows + (row ? 1 : 0);
            Item.ModifyTag(row ? RowsTag : ColumnsTag, tag => tag.Enable().SetInt(row ? rows : columns), skipValidate: true);
            RefreshValue();
            ResizeArea(columns, rows);
        }

        private int ReadSide(string tag) => Item.state.dict.TryGetValue(tag, out var value)
            ? Math.Max(InitialSide, value.GetInt()) : InitialSide;

        private void ResizeArea(int columns, int rows)
        {
            ui.Area.SetShape(columns, rows);
            ui.Refresh();
        }

        internal void DisposeArea()
        {
            ui.Close();
            Item.CloseContentWindow(includeChildren: true);
            GeneralHelper.DestroyGameItems(GraphUtils.FindChildrenType<GameItem>(ui.UpgradeWindow));
            ui.UpgradeWindow.Destroy();
            Item.DestroyAreaWindow();
            ui = null;
        }
    }
}
