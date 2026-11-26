using System.Collections.Generic;
using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal sealed class IndustryDisk : GameItemElement, Controllable<IndustryDiskController>
    {
        internal const string ItemId = "industry_disk";
        internal const string IngotId = "metal_ingot";
        internal const int BasePrice = 400;

        public IndustryDiskController Controller { get; }
        public override List<GraphNodeStorage> children =>
            Controller is { IsMaterialized: true } controller ? controller.GetAreaChildren() : base.children;

        private IndustryDisk() : base(ItemId, "Items/itematlas", "unknown")
        {
            unitValue = BasePrice;
            SetSpriteAndShapeFromMod(DigitalLogistics.Instance.Manifest.ID, ItemId)
                .SetShape(new GridShapeBuilder().SetDataFill(3, 2));
            name = DigitalLogistics.Localize("item.industry_disk.name");
            shortDescription = DigitalLogistics.Localize("item.industry_disk.desc");
            flavorText = DigitalLogistics.Localize("item.industry_disk.flavor");
            SetGameItemType("STORAGE");
            ContainerHelper.InitContainerItemTagOnly(this);
            EnableTag(ContainerHelper.NESTABLE_DEVICE_TAG);
            EnableTag(GeneralHelper.IS_UNLOAD_DISABLED_TAG);
            mayStackItemFunc = (_, _) => false;
            Controller = new IndustryDiskController(this);
            onSlotRemoveItemFunc += (_, _, _) => Controller.Unmount(save: true);
            onLoaded += _ => Controller.RefreshValue();
        }

        internal static GameItem Create()
        {
            var disk = new IndustryDisk();
            disk.Controller.RestoreCreatedArea();
            return disk;
        }

        internal void DestroyAreaWindow() => DestroyContentWindow();

        public override void Destroy()
        {
            if (Controller is { IsMaterialized: true } controller) controller.DisposeArea();
            base.Destroy();
        }
    }
}
