using System;
using DigitalLogistics.Filtering;
using DigitalLogistics.Storage.Disks;
using Newtonsoft.Json.Linq;

namespace DigitalLogistics.Item.Controller
{
    internal abstract class AbstractDiskController : Controller<AbstractDisk>
    {
        private const string DiskIdTag = "DIGITAL_LOGISTICS_DISK_UUID_STRING";
        private static readonly CachedItemExpression AllowAll = CachedItemExpression.Constant(true);

        public AbstractDisk Item { get; }
        internal Guid? DiskId => Item.state.dict.TryGetValue(DiskIdTag, out var tag)
            && Guid.TryParse(tag.GetString(), out var id) ? id : null;
        internal double UsedCapacity => GetUsedCapacity(ReadStorage());
        internal string DiskName => CustomDiskName(ReadStorage()) ?? Item.GetDisplayName();
        internal CachedItemExpression Filter
        {
            get
            {
                string filter = Configuration(ReadStorage())?.Value<string>("filter");
                return string.IsNullOrWhiteSpace(filter) ? AllowAll : CachedItemExpressionParser.Parse(filter);
            }
        }

        protected AbstractDiskController(AbstractDisk item) => Item = item;
        protected abstract double GetUsedCapacity(StorageDiskData data);
        protected virtual void InitializeStorage(StorageDiskData data) { }

        internal (string CustomName, double Used, int Total) ReadCapacity()
        {
            var data = ReadStorage();
            return (CustomDiskName(data), GetUsedCapacity(data), Item.Capacity);
        }

        internal StorageDiskData GetStorage()
        {
            if (Item.Capacity == 0) return null;
            if (DiskId is Guid id) return StorageDiskStore.Get(id);

            id = Guid.NewGuid();
            var data = new StorageDiskData();
            data.Metadata["type"] = Item.StorageType;
            InitializeStorage(data);
            StorageDiskStore.Set(id, data);
            Item.ModifyTag(DiskIdTag, tag => tag.SetString(id.ToString("D")), skipValidate: true);
            return data;
        }

        private StorageDiskData ReadStorage() => DiskId is Guid id ? StorageDiskStore.Get(id) : null;
        private static JObject Configuration(StorageDiskData data) => data?.Metadata["config"] as JObject;

        private string CustomDiskName(StorageDiskData data)
        {
            string customName = Configuration(data)?.Value<string>("name");
            return string.IsNullOrWhiteSpace(customName) || customName == Item.GetDisplayName() ? null : customName;
        }
    }
}
