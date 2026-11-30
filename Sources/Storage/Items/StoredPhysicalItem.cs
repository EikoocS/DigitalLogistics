using DigitalLogistics.Storage.Transfers;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Storage.Items
{
    internal class StoredPhysicalItem : PhysicalItem, IStoredItem
    {
        private readonly InventoryStorageProvider provider;
        public ItemStorageProvider Provider => provider;

        public StoredPhysicalItem(GameItem item, InventoryStorageProvider provider) : base(item)
        {
            this.provider = provider;
        }

        public ItemTransferOffer OpenOffer() => VerifyValidity() ? ItemTransferOffer.ForPhysical(item) : null;

        public override bool VerifyValidity() =>
            provider.Available && !ItemPinHelper.IsPinned(item) && base.VerifyValidity() && provider.FindIndexedItem(UniqueId) != null;
    }
}
