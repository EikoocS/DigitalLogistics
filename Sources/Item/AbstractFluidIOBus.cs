using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal abstract class AbstractFluidIOBus : AbstractBus
    {
        protected AbstractFluidIOBus(string id) : base(id, 200) => BindController(new FluidIOBusController(this));

        internal static bool IsIO(GameItem item) =>
            item?.identifier is FluidInputBus.ItemId or FluidOutputBus.ItemId or FluidInputOutputBus.ItemId;
    }
}
