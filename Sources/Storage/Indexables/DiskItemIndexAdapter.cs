using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Storage.Disk;

namespace DigitalLogistics.Storage.Indexables
{
    internal sealed class DiskItemIndexAdapter : Indexable<ItemDiskData.Entry>
    {
        private readonly ItemDiskData data;

        internal DiskItemIndexAdapter(ItemDiskData data) => this.data = data;

        public event Action<ItemDiskData.Entry> UnitAdded
        {
            add => data.EntryAdded += value;
            remove => data.EntryAdded -= value;
        }

        public event Action<ItemDiskData.Entry> UnitRemoved
        {
            add => data.EntryRemoved += value;
            remove => data.EntryRemoved -= value;
        }

        public IEnumerable<ItemDiskData.Entry> Enumerate() => data.Items.ToArray();
        public bool Contains(int id) => data.Items.Any(entry => entry.Id == id);
    }
}
