using System;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Storage
{
    internal sealed class FluidEndpoint
    {
        private readonly GameItem owner;
        private readonly GameItem container;
        private readonly GameInventory inventory;
        internal string Key { get; }
        internal string Name { get; }
        internal bool Available => !ItemAccess.IsPinnedOrBlocked(owner);

        internal static bool IsContainer(GameItem item) => item is GameItemElement element
            && !element.IsDestroyed() && item.unitCount > 0 && item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG);

        internal FluidEndpoint(GameItem container) : this(container, null)
        {
        }

        internal FluidEndpoint(GameItem owner, GameInventory inventory)
        {
            this.owner = owner;
            this.inventory = inventory;
            container = inventory == null ? owner : null;
            Key = inventory == null ? "fluid:" + owner.GetUniqueID() : InventoryLinkRegistry.GetKey(inventory, owner);
            Name = inventory == null ? owner.GetDisplayName(preferCustomName: true)
                : InventoryLinkRegistry.GetName(inventory, owner);
        }

        internal (GameItem Container, TransferMember<GameFluid> Member)[] GetTransfers()
        {
            if (!Available) return Array.Empty<(GameItem, TransferMember<GameFluid>)>();
            var items = inventory == null ? new[] { container } : inventory.childItems.AsEnumerable();
            return items.Where(item => IsContainer(item) && !ItemAccess.IsBlocked(item))
                .Select(item => (item, new TransferMember<GameFluid>(new ContainerFluidTransferAdapter(item)))).ToArray();
        }
    }
}
