using DigitalLogistics.Buses;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class StorageBusController : AbstractInventoryBusController
    {
        internal override IEnumerable<object> Configurations =>
            InventoryLinks.Select(link => StorageBusManager.GetConfiguration(link.Inventory));
        protected override void OnConnected(InventoryLinkRegistry.InventoryLink link) => StorageBusManager.Connect(link);
        protected override void OnDisconnected(InventoryLinkRegistry.InventoryLink link) => StorageBusManager.Disconnect(link);

        internal StorageBusController(StorageBus item) : base(item) { }

        protected override bool CanTargetExternal(GameItem target) =>
            target is not AbstractDisk && base.CanTargetExternal(target);
    }
}
