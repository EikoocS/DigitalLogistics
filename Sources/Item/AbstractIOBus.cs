using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal abstract class AbstractIOBus : AbstractBus
    {
        protected AbstractIOBus(string id) : base(id, 200) => BindController(new IOBusController(this));
    }
}
