using DigitalLogistics.Filtering;
using DigitalLogistics.Persistence;
using DigitalLogistics.Tracing;
using Newtonsoft.Json;

namespace DigitalLogistics.Storage.Disk
{
    internal abstract class DiskPartitionData
    {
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
