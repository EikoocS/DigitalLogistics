using System.Collections.Generic;

namespace DigitalLogistics.Buses
{
    internal interface ITransferBus
    {
        IEnumerable<LogisticsScheduler.Binding> Transfers { get; }
    }
}
