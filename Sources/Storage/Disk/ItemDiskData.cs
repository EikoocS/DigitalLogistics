using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class ItemDiskData : DiskPartitionData
    {
        internal sealed class Entry
        {
            public int Id;
            public int Count;
            public int Cells;
            public string Item;
        }

        [JsonProperty("capacityCells", Required = Required.Always)]
        internal int CapacityCells { get; set; }

        [JsonProperty("items")]
        internal List<Entry> Items { get; private set; } = new();

        internal int UsedCells => Items.Sum(item => item.Cells);
    }
}
