using System.Collections.Generic;
using DigitalLogistics.Buses;
using DigitalLogistics.Item.Controller;
using DigitalLogistics.UI.Buses;
using UnityEngine;

namespace DigitalLogistics.Item
{
    internal abstract class AbstractBus : GameItemElement, Controllable<AbstractBusController>
    {
        public AbstractBusController Controller { get; private set; }

        protected AbstractBus(string id, long price) : base(id, "Items/itematlas", "unknown")
        {
            SetSpriteAndShapeFromMod(DigitalLogistics.Instance.Manifest.ID, id)
                .SetShape(new GridShapeBuilder().SetDataFill(3, 1))
                .SetValue(price);
        }

        protected void BindController(AbstractBusController controller)
        {
            Controller = controller;
            SetContentWindow(BusUI.Create(this));
            RefreshWindowState();
            SetGameItemType("MACHINE");
            EnableTag(GeneralHelper.IS_UNLOAD_DISABLED_TAG);
            shortDescription = DigitalLogistics.Localize($"item.{identifier}.desc");
            flavorText = DigitalLogistics.Localize($"item.{identifier}.flavor");
            mayToggleSlotItemFunc = (_, _, _) => true;
            canToggleSlotItemFunc = (_, _, _) => true;
            onToggleSlotItemFunc += (_, _, _) => controller.Toggle();
            onSlotAddItemFunc += (_, inventory, _) => controller.Connect(inventory);
            onSlotRemoveItemFunc += (_, _, _) => controller.Disconnect();
            onLoaded += _ =>
            {
                UpdateAppearance();
                if (parentInventory != null) controller.Connect(parentInventory);
            };
            mayActivateSlotItemFunc = (_, _, _) => controller is ITransferBus;
            canActivateSlotItemFunc = (_, _, _) => controller.CanExecute;
            onActivateSlotItemFunc = (_, _, _) => BusRuntime.RunManually(controller);
            EnableTag(GeneralHelper.CONFIGURE_TAG);
            onConfigureSlotItemFunc = (_, _, _) =>
            {
                controller.Refresh();
                contentWindow.Show();
            };
            getItemSpriteModifierForItemFunc = self => new List<ItemSpriteModifier>
            {
                new(((GameItemElement)self).ResolveSpriteByName(GetStatusSpriteId()), Vector2.zero)
            };
            UpdateAppearance();
        }

        internal static bool IsBus(GameItem item) => IsBusIdentifier(item?.identifier);

        internal static bool IsBusIdentifier(string identifier) => identifier is StorageBus.ItemId
            or InputBus.ItemId or OutputBus.ItemId or InputOutputBus.ItemId
            or FluidStorageBus.ItemId or FluidInputBus.ItemId or FluidOutputBus.ItemId or FluidInputOutputBus.ItemId;

        internal static bool IsEnabledBus(GameItem item) => IsBus(item) && AbstractBusController.GetMode(item) != BusMode.Disabled;

        private string Mode => Controller.Mode switch
        {
            BusMode.Disabled => "disabled",
            BusMode.Internal => "internal",
            _ => "external"
        };

        private string GetStatusSpriteId()
        {
            string family = AbstractFluidIOBus.IsIO(this) || identifier == FluidStorageBus.ItemId ? "fluid_bus" : "bus";
            return $"{family}_status_{Mode}";
        }

        internal void UpdateAppearance()
        {
            string modId = DigitalLogistics.Instance.Manifest.ID;
            SetSprite(modId, identifier);
            string modeName = ModHelper.GetLocalized(modId, $"item.bus.mode.{Mode}");
            name = ModHelper.GetLocalized(modId, $"item.{identifier}.name", modeName);
            contentWindow.SetTitle(GetDisplayName(preferCustomName: true));
            Validate();
        }

        internal void RefreshWindowState()
        {
            if (Controller.Disabled) contentWindow.Lock();
            else if (contentWindow.isLocked) contentWindow.Unlock();
        }
    }
}
