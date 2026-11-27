using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class DiskLayout
    {
        [JsonProperty("name")]
        internal string Name { get; set; } = string.Empty;

        [JsonProperty("partitions")]
        internal List<Guid> Partitions { get; private set; } = new();
    }
}
