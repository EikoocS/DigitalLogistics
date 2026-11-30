using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Storage.Items
{
    internal interface IStoredItem
    {
        ItemStorageProvider Provider { get; }
        ItemTransferOffer OpenOffer();
    }
}
