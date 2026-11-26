using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal sealed class FluidStorageBus : AbstractBus
    {
        internal const string ItemId = "fluid_storage_bus";
        internal FluidStorageBus() : base(ItemId, 120) => BindController(new FluidStorageBusController(this));
    }
}
