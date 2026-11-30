using DigitalLogistics.Storage.Indexables;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Providers
{
    public sealed class InventoryStorageProvider : ItemStorageProvider
    {
        public InventoryStorageProvider(GameInventory inventory, string name = "Unnamed")
            : this(new InventoryItemIndexAdapter(inventory), name) { }

        internal InventoryStorageProvider(InventoryItemIndexAdapter source, string name) : base(() => source.Available)
        {
            Name = name;
            BindIndex(source, item => item.uniqueId, item => new StoredPhysicalItem(item, this));
        }
    }
}
