using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Buses;
using DigitalLogistics.Storage;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class FluidStorageBusController : AbstractBusController
    {
        private readonly HashSet<GameItem> links = new();
        protected override bool HasLinks => links.Count > 0;
        internal override IEnumerable<object> Configurations => links
            .Select(FluidStorageBusManager.GetConfiguration);
        internal FluidStorageBusController(FluidStorageBus item) : base(item) { }
        protected override bool CanTargetExternal(GameItem target) => target is not AbstractDisk && FluidEndpoint.IsContainer(target);

        protected override void UpdateLinks(IEnumerable<GameItem> targets)
        {
            var desired = targets.Where(CanTargetExternal).ToHashSet();
            foreach (var item in links.Except(desired).ToArray()) Release(item);
            foreach (var item in desired)
            {
                if (ItemAccess.IsBlocked(item) || !links.Add(item)) continue;
                FluidStorageBusManager.Connect(item);
            }
        }

        private void Release(GameItem item)
        {
            FluidStorageBusManager.Disconnect(item);
            links.Remove(item);
        }
        protected override void ClearLinks()
        {
            foreach (var item in links.ToArray()) Release(item);
        }
    }
}
