using System.Collections.Generic;
using DigitalLogistics.Filtering;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Buses
{
    internal static class FluidStorageBusManager
    {
        internal sealed class Connection
        {
            internal StorageBusConfiguration Configuration;
            internal ContainerFluidTransferAdapter Transfer;
            internal GameItem Container;
            internal int References;
            internal string DefaultName;
        }

        private static readonly Dictionary<GameItem, Connection> active = new();
        internal static Connection GetConfiguration(GameItem container) => active[container];

        internal static void Connect(GameItem container)
        {
            if (!active.TryGetValue(container, out var connection))
            {
                var configuration = BusConfigurationStore.GetTarget<StorageBusConfiguration>(
                    "fluid:" + container.GetUniqueID(), BusActions.FluidStorage);
                connection = new Connection
                {
                    Container = container,
                    Transfer = new ContainerFluidTransferAdapter(container),
                    DefaultName = container.GetDisplayName(preferCustomName: true),
                    Configuration = configuration
                };
                active.Add(container, connection);
                ApplyConfiguration(connection);
            }
            connection.References++;
        }

        internal static void Disconnect(GameItem container)
        {
            var connection = active[container];
            if (--connection.References > 0) return;
            TransferNetwork.Fluids.Remove(container);
            active.Remove(container);
        }

        internal static void ApplyConfiguration(Connection connection)
        {
            var configuration = connection.Configuration;
            if (configuration.Disabled) TransferNetwork.Fluids.Remove(connection.Container);
            else
            {
                var filter = string.IsNullOrWhiteSpace(configuration.Filter)
                    ? CachedItemExpression.Constant(true) : CachedItemExpressionParser.Parse(configuration.Filter);
                TransferNetwork.Fluids.Set(connection.Container, new(connection.Transfer, configuration.Priority, filter));
            }
        }

        internal static void Clear()
        {
            foreach (var container in active.Keys) TransferNetwork.Fluids.Remove(container);
            active.Clear();
        }
    }
}
