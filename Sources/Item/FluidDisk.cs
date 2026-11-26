using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal sealed class FluidDisk : AbstractDisk
    {
        internal const string FamilyId = "fluid_disk";
        internal override string StorageType => "fluid";
        protected override string CapacityFormat => "#,0.######";
        protected override string CapacityUnit => " L";
        private FluidDisk(string id, string tier, int capacity) : base(id, FamilyId, tier, capacity) =>
            Controller = new FluidDiskController(this);
        internal static GameItem Create(string id, string tier, int capacity) => new FluidDisk(id, tier, capacity);
    }
}
