using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal sealed class StorageBus : AbstractBus
    {
        internal const string ItemId = "storage_bus";
        internal StorageBus() : base(ItemId, 120) => BindController(new StorageBusController(this));
    }
}
