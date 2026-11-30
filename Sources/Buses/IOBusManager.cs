using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Item.Controller;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Buses
{
    internal static class IOBusManager
    {
        internal sealed class Connection
        {
            internal TransferBusConfiguration Configuration;
            internal GameItem Bus;
            internal InventoryLinkRegistry.InventoryLink Link;
            internal LogisticsScheduler.Binding[] Polling;
            internal string DefaultName => Link.Name;
            internal string DefaultFilter => Bus.identifier == InputBus.ItemId ? "True" : "False";
        }

        private static readonly Dictionary<GameItem, List<Connection>> active = new();
        internal static IEnumerable<Connection> GetConfigurations(GameItem bus) =>
            active.TryGetValue(bus, out var links) ? links : Enumerable.Empty<Connection>();

        internal static void Acquire(GameItem bus, InventoryLinkRegistry.InventoryLink link)
        {
            var configuration = BusConfigurationStore.GetTarget<TransferBusConfiguration>(
                link.Key, BusActions.ForTransfer(bus));
            var connection = new Connection { Configuration = configuration, Bus = bus, Link = link };
            if (!active.TryGetValue(bus, out var links)) active.Add(bus, links = new());
            links.Add(connection);
            connection.Polling = BusRuntime.BindTransfers(bus, configuration, IOBusController.CanInput(bus),
                IOBusController.CanOutput(bus), fluid: false, () => link.Transfer.Available,
                (input, limit) => Transfer(connection, input, limit));
        }

        internal static void Release(GameItem bus, GameInventory inventory)
        {
            var links = active[bus];
            var connection = links.Single(row => row.Link.Inventory == inventory);
            foreach (var binding in connection.Polling) binding.Dispose();
            links.Remove(connection);
            if (links.Count == 0) active.Remove(bus);
        }

        internal static void Clear()
        {
            foreach (var bus in active.Keys.ToArray())
                foreach (var connection in active[bus].ToArray()) Release(bus, connection.Link.Inventory);
        }

        private static int Transfer(Connection connection, bool input, int limit)
        {
            var link = connection.Link;
            var filter = connection.Configuration.GetExpression(connection.DefaultFilter);
            if (input && connection.Bus.identifier == InputOutputBus.ItemId) filter = filter.Not();
            var expression = new TransferExpression<GameItem>(filter, id => !AbstractBus.IsBusIdentifier(id));
            if (!expression.CanMatch) return 0;
            var network = TransferNetwork.Items.Excluding(key => ReferenceEquals(key, link.Inventory));
            var channel = input
                ? new TransferChannel<GameItem>(link.Transfer, network, expression)
                : new TransferChannel<GameItem>(network, link.Transfer, expression);
            return (int)channel.Transfer(limit);
        }
    }
}
