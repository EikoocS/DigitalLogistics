using DigitalLogistics.Storage.Disks;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class ItemDiskController : AbstractDiskController
    {
        internal ItemDiskController(ItemDisk item) : base(item) { }
        protected override double GetUsedCapacity(StorageDiskData data) => data?.UsedCells ?? 0;
    }
}
