using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Item.Controller;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Buses
{
    internal static class FluidIOBusManager
    {
        internal sealed class Connection
        {
            internal FluidTransferBusConfiguration Configuration;
            internal GameItem Bus;
            internal FluidEndpoint Endpoint;
            internal LogisticsScheduler.Binding[] Polling;
            internal string DefaultName => Endpoint.Name;
            internal string DefaultFilter => Bus.identifier == FluidInputBus.ItemId ? "True" : "False";
        }

        private static readonly Dictionary<GameItem, List<Connection>> active = new();
        internal static IEnumerable<Connection> GetConfigurations(GameItem bus) =>
            active.TryGetValue(bus, out var connections) ? connections : Enumerable.Empty<Connection>();

        internal static void Acquire(GameItem bus, FluidEndpoint endpoint)
        {
            var configuration = BusConfigurationStore.GetTarget<FluidTransferBusConfiguration>(
                endpoint.Key, BusActions.ForTransfer(bus));
            var connection = new Connection { Configuration = configuration, Bus = bus, Endpoint = endpoint };
            if (!active.TryGetValue(bus, out var connections)) active.Add(bus, connections = new());
            connections.Add(connection);
            connection.Polling = BusRuntime.BindTransfers(bus, configuration, FluidIOBusController.CanInput(bus),
                FluidIOBusController.CanOutput(bus), fluid: true, () => endpoint.Available,
                (input, limit) => Transfer(connection, input, limit));
        }

        internal static void Release(GameItem bus, FluidEndpoint endpoint)
        {
            var connections = active[bus];
            var connection = connections.Single(row => row.Endpoint == endpoint);
            foreach (var binding in connection.Polling) binding.Dispose();
            connections.Remove(connection);
            if (connections.Count != 0) return;
            active.Remove(bus);
        }

        internal static void Clear()
        {
            foreach (var bus in active.Keys.ToArray())
                foreach (var connection in active[bus].ToArray()) Release(bus, connection.Endpoint);
        }

        private static int Transfer(Connection connection, bool input, int limit)
        {
            var localMembers = connection.Endpoint.GetTransfers();
            var containers = localMembers.Select(entry => entry.Container).ToHashSet();
            bool avoidMixing = !input && connection.Configuration.AvoidMixing;
            var local = TransferNetwork.Fluids.ForMembers(() => localMembers
                .Where(entry => !avoidMixing || WaterHelper.GetTotalVolume(entry.Container) == 0)
                .Select(entry => entry.Member));
            var network = TransferNetwork.Fluids.Excluding(key => key is GameItem container && containers.Contains(container));
            var filter = connection.Configuration.GetExpression(connection.DefaultFilter);
            if (input && connection.Bus.identifier == FluidInputOutputBus.ItemId) filter = filter.Not();
            var expression = new TransferExpression<GameFluid>(filter);
            return (int)TransferChannel<GameFluid>.TransferUpToConsumed(input ? local : network,
                input ? network : local, expression, limit);
        }
    }
}
