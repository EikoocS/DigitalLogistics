using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Filtering;
using DigitalLogistics.Item;
using DigitalLogistics.Persistence;
using DigitalLogistics.Tracing;
using Newtonsoft.Json;

namespace DigitalLogistics.Storage.Disk
{
    internal abstract class DiskPartitionData
    {
        private readonly HashSet<GameItem> owners = new();
        internal Guid Id { get; set; }
        protected GameItem AccessibleOwner => owners.FirstOrDefault(owner => !ItemAccess.IsPinnedOrBlocked(owner));
        internal bool Available => AccessibleOwner != null;
        internal event Action Changed;

        internal bool Attach(GameItem owner) => owners.Add(owner) && owners.Count == 1;
        internal bool Detach(GameItem owner) => owners.Remove(owner) && owners.Count == 0;

        internal void SaveChanges()
        {
            DiskStore.SetPartition(Id, this);
            Changed?.Invoke();
        }

        [JsonProperty("name")]
        internal string Name { get; set; } = string.Empty;

        [JsonProperty("filter")]
        internal string Filter { get; set; } = string.Empty;

        [JsonProperty("priority")]
        internal int Priority { get; set; }

        internal CachedItemExpression ReadFilter() => string.IsNullOrWhiteSpace(Filter)
            ? CachedItemExpression.Constant(true) : CachedItemExpressionParser.Parse(Filter);

        internal string Encode(bool measure, out DiskPayloadSize size) =>
            DiskPayloadCodec.Encode(text =>
            {
                using var json = new JsonTextWriter(text) { CloseOutput = false };
                JsonSerializer.Create().Serialize(json, this);
            }, measure, out size);

        internal static T Decode<T>(string value) where T : DiskPartitionData =>
            DiskPayloadCodec.Decode(value, text =>
            {
                using var json = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
                return JsonSerializer.Create().Deserialize<T>(json);
            });
    }
}
