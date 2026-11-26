using DigitalLogistics.Buses;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class IOBusController : AbstractInventoryBusController, ITransferBus
    {
        internal override IEnumerable<object> Configurations => IOBusManager.GetConfigurations(Item);
        protected override void OnConnected(SharedProviderRegistry.InventoryLink link) => IOBusManager.Acquire(Item, link);
        protected override void OnDisconnected(SharedProviderRegistry.InventoryLink link) => IOBusManager.Release(Item, link.Inventory);

        internal IOBusController(AbstractIOBus item) : base(item) { }
        internal static bool CanInput(GameItem item) => item.identifier != OutputBus.ItemId;
        internal static bool CanOutput(GameItem item) => item.identifier != InputBus.ItemId;

        public IEnumerable<LogisticsScheduler.Binding> Transfers =>
            IOBusManager.GetConfigurations(Item).SelectMany(connection => connection.Polling);
    }
}
