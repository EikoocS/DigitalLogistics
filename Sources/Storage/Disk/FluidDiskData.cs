using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace DigitalLogistics.Storage.Disk
{
    internal sealed class FluidDiskData : DiskPartitionData
    {
        private TagSystem fluid = new();

        [JsonProperty("fluid")]
        private string EncodedFluid
        {
            get => JsonUtility.ToJson(new SaveItemNode { itemState = fluid });
            set => fluid = JsonUtility.FromJson<SaveItemNode>(value).itemState;
        }

        internal long VolumeUL => Liquid.Liquids.Sum(liquid => ReadVolume(liquid.currentPart));
        internal long CapacityUL
        {
            get => ReadVolume(WaterHelper.LIQUID_CONTAINER_CAPACITY);
            set => fluid.GetTag(WaterHelper.LIQUID_CONTAINER_CAPACITY).Enable().SetLong(value);
        }
        internal double Temperature
        {
            get => ReadTag(ChemicalHelper.CONTAINER_TEMP_TAG)?.GetDouble() ?? 0;
            set => fluid.GetTag(ChemicalHelper.CONTAINER_TEMP_TAG).Enable().SetDouble(value);
        }

        internal TagState ReadTag(string key) => fluid.TryGetTag(key, out var value) ? value.Clone() : null;
        internal long ReadVolume(string key) => fluid.TryGetTag(key, out var tag) ? tag.GetLong() : 0;
        internal long[] ReadParts() => Liquid.Liquids.Select(liquid => ReadVolume(liquid.currentPart)).ToArray();
        internal void SetPart(int index, long volumeUL) =>
            fluid.GetTag(Liquid.Liquids[index].currentPart).Enable().SetLong(volumeUL);

        internal void ReceiveTemperature(long existing, int added, double temperature)
        {
            if (added > 0) Temperature = (existing * Temperature + added * temperature) / (existing + (double)added);
        }
    }
}
