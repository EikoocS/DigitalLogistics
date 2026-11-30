using System;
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
        private readonly List<Entry> items = new();

        internal IReadOnlyList<Entry> Items => items;
        internal int UsedCells => items.Sum(item => item.Cells);
        internal event Action<Entry> EntryAdded;
        internal event Action<Entry> EntryRemoved;

        internal void AddEntry(Entry entry)
        {
            items.Add(entry);
            EntryAdded?.Invoke(entry);
        }

        internal void RemoveEntry(Entry entry)
        {
            if (items.Remove(entry)) EntryRemoved?.Invoke(entry);
        }
    }
}
