using DigitalLogistics.Item.Controller;
using DigitalLogistics.UI;

namespace DigitalLogistics.Item
{
    internal abstract class AbstractHopper : GameItemElement, Controllable<HopperController>
    {
        private readonly HopperUI ui;

        public HopperController Controller { get; }
        internal bool IsFluid => identifier == FluidHopper.ItemId;

        protected AbstractHopper(string id) : base(id, "Items/itematlas", "unknown")
        {
            unitValue = 150;
            SetSpriteAndShapeFromMod(DigitalLogistics.Instance.Manifest.ID, id)
                .SetShape(new GridShapeBuilder().SetDataFill(2, 1));
            SetGameItemType("MACHINE");
            EnableTag(GeneralHelper.IS_UNLOAD_DISABLED_TAG);
            EnableTag(GeneralHelper.CONFIGURE_TAG);
            shortDescription = DigitalLogistics.Localize($"item.{id}.desc");
            flavorText = DigitalLogistics.Localize($"item.{id}.flavor");
            Controller = new HopperController(this);
            ui = new HopperUI(Controller);
            SetContentWindow(ui.Window);
            mayToggleSlotItemFunc = (_, _, _) => true;
            canToggleSlotItemFunc = (_, _, _) => true;
            onToggleSlotItemFunc += (_, _, _) => Controller.Toggle();
            mayActivateSlotItemFunc = (_, _, _) => true;
            canActivateSlotItemFunc = (_, _, _) => Controller.CanTransfer;
            onActivateSlotItemFunc = (_, _, _) => Controller.Activate();
            onConfigureSlotItemFunc = (_, _, _) =>
            {
                Controller.RefreshLinks();
                ui.Refresh();
                contentWindow.Show();
            };
            onSlotAddItemFunc += (_, inventory, _) => Controller.Connect(inventory);
            onSlotRemoveItemFunc += (_, _, _) => Controller.Disconnect();
            onLoaded += _ => Controller.Load();
            UpdateAppearance();
        }

        internal void RefreshWindow() => ui.Refresh();

        internal void UpdateAppearance()
        {
            string suffix = Controller.Configuration.Disabled ? "_disabled" : "";
            SetSprite(DigitalLogistics.Instance.Manifest.ID, identifier + suffix);
            string state = Controller.Configuration.Disabled ? "disabled." : "";
            name = DigitalLogistics.Localize($"item.{identifier}.{state}name");
            contentWindow.SetTitle(GetDisplayName(preferCustomName: true));
            Validate();
        }
    }
}
