using System.Linq;
using DigitalLogistics.Storage.Disks;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class FluidDiskController : AbstractDiskController
    {
        private const long MicrolitersPerLiter = 1_000_000;

        internal FluidDiskController(FluidDisk item) : base(item) { }

        protected override double GetUsedCapacity(StorageDiskData data) => data == null ? 0
            : Liquid.Liquids.Sum(liquid => data.Fluid.GetTag(liquid.currentPart).GetLong()) / (double)MicrolitersPerLiter;

        protected override void InitializeStorage(StorageDiskData data)
        {
            data.Fluid.GetTag(WaterHelper.LIQUID_CONTAINER_CAPACITY).Enable().SetLong(Item.Capacity * MicrolitersPerLiter);
            data.Fluid.GetTag(ChemicalHelper.CONTAINER_TEMP_TAG).Enable().SetDouble(24);
        }
    }
}
