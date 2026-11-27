using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage.Disk;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class FluidDiskController : AbstractDiskController
    {
        private const long MicrolitersPerLiter = 1_000_000;
        private long DiskCapacityUL => Item.Capacity * MicrolitersPerLiter;

        internal FluidDiskController(FluidDisk item) : base(item) { }

        internal override double UsedCapacity =>
            ReadPartitions<FluidDiskData>().Sum(partition => partition.Data.VolumeUL) / (double)MicrolitersPerLiter;
        internal IEnumerable<(Guid Id, FluidDiskData Data)> MountPartitions() =>
            MountPartitions(() => new FluidDiskData { CapacityUL = DiskCapacityUL, Temperature = 24 });

        internal Guid CreatePartition(long capacityUL, string name, string filter, int priority = 0)
        {
            long allocated = ReadPartitions<FluidDiskData>().Sum(partition => partition.Data.CapacityUL);
            ValidatePartitionCapacity(capacityUL, 0, DiskCapacityUL - allocated);
            return AddPartition(new FluidDiskData
            {
                CapacityUL = capacityUL, Temperature = 24, Name = name, Filter = filter, Priority = priority
            });
        }

        internal void ResizePartition(Guid id, long capacityUL)
        {
            var partitions = ReadPartitions<FluidDiskData>().ToArray();
            var data = partitions.Single(partition => partition.Id == id).Data;
            long other = partitions.Where(partition => partition.Id != id).Sum(partition => partition.Data.CapacityUL);
            ValidatePartitionCapacity(capacityUL, data.VolumeUL, DiskCapacityUL - other);
            data.CapacityUL = capacityUL;
            DiskStore.SetPartition(id, data);
        }
    }
}
