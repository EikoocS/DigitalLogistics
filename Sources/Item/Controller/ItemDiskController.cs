using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class ItemDiskController : AbstractDiskController
    {
        internal ItemDiskController(ItemDisk item) : base(item) { }
        internal override double UsedCapacity => ReadPartitions<ItemDiskData>().Sum(partition => partition.Data.UsedCells);
        internal IEnumerable<(Guid Id, ItemDiskData Data)> MountPartitions() =>
            MountPartitions(() => new ItemDiskData { CapacityCells = Item.Capacity });

        internal Guid CreatePartition(int capacityCells, string name, string filter, int priority = 0)
        {
            long allocated = ReadPartitions<ItemDiskData>().Sum(partition => (long)partition.Data.CapacityCells);
            ValidatePartitionCapacity(capacityCells, 0, Item.Capacity - allocated);
            return AddPartition(new ItemDiskData
            {
                CapacityCells = capacityCells, Name = name, Filter = filter, Priority = priority
            });
        }

        internal void ResizePartition(Guid id, int capacityCells)
        {
            var partitions = ReadPartitions<ItemDiskData>().ToArray();
            var data = partitions.Single(partition => partition.Id == id).Data;
            long other = partitions.Where(partition => partition.Id != id).Sum(partition => (long)partition.Data.CapacityCells);
            ValidatePartitionCapacity(capacityCells, data.UsedCells, Item.Capacity - other);
            data.CapacityCells = capacityCells;
            DiskStore.SetPartition(id, data);
        }
    }
}
