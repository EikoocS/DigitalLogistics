using DigitalLogistics.Persistence;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class IndustryDiskData
    {
        internal string Snapshot { get; }
        internal IndustryDiskData(string snapshot) => Snapshot = snapshot;
        internal string Encode() => DiskPayloadCodec.Encode(text => text.Write(Snapshot), false, out _);
        internal static IndustryDiskData Decode(string payload) =>
            new(DiskPayloadCodec.Decode(payload, text => text.ReadToEnd()));
    }
}
