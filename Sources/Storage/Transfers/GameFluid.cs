using System.Collections.Generic;

namespace DigitalLogistics.Storage.Transfers
{
    internal interface GameFluid
    {
        IReadOnlyList<long> PartsUL { get; }
        long VolumeUL { get; }
        double Temperature { get; }
    }
}
