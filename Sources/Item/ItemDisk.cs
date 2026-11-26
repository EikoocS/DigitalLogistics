using DigitalLogistics.Item.Controller;

namespace DigitalLogistics.Item
{
    internal sealed class ItemDisk : AbstractDisk
    {
        internal const string FamilyId = "item_disk";
        internal override string StorageType => "item";
        private ItemDisk(string id, string tier, int capacity) : base(id, FamilyId, tier, capacity) =>
            Controller = new ItemDiskController(this);
        internal static GameItem Create(string id, string tier, int capacity) => new ItemDisk(id, tier, capacity);
    }
}
