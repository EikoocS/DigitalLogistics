using System.Collections.Generic;
using DigitalLogistics.Filtering;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.Buses
{
    internal static class StorageBusManager
    {
        internal sealed class Connection
        {
            internal StorageBusConfiguration Configuration;
            internal InventoryLinkRegistry.InventoryLink Link;
            internal int References;
            internal string DefaultName => Link.Name;
        }

        private static readonly Dictionary<GameInventory, Connection> active = new();

        internal static Connection GetConfiguration(GameInventory inventory) => active[inventory];

        internal static void Connect(InventoryLinkRegistry.InventoryLink link)
        {
            if (!active.TryGetValue(link.Inventory, out var connection))
            {
                var configuration = BusConfigurationStore.GetTarget<StorageBusConfiguration>(link.Key, BusActions.ItemStorage);
                connection = new Connection { Configuration = configuration, Link = link };
                active.Add(link.Inventory, connection);
                ApplyConfiguration(connection);
            }
            connection.References++;
        }

        internal static void Disconnect(InventoryLinkRegistry.InventoryLink link)
        {
            var connection = active[link.Inventory];
            if (--connection.References > 0) return;
            Unregister(link);
            active.Remove(link.Inventory);
        }

        internal static void ApplyConfiguration(Connection connection)
        {
            var configuration = connection.Configuration;
            var link = connection.Link;
            if (configuration.Disabled) Unregister(link);
            else
            {
                var filter = string.IsNullOrWhiteSpace(configuration.Filter)
                    ? CachedItemExpression.Constant(true) : CachedItemExpressionParser.Parse(configuration.Filter);
                var provider = link.GetProvider();
                provider.Name = string.IsNullOrEmpty(configuration.Name) ? connection.DefaultName : configuration.Name;
                provider.Priority = configuration.Priority;
                provider.Filter = filter;
                TransferNetwork.Items.Set(link.Inventory, new(link.Transfer, configuration.Priority, filter));
                DigitalLogistics.Manager.Register(provider);
                DigitalLogistics.Manager.NotifyChanged();
            }
        }

        private static void Unregister(InventoryLinkRegistry.InventoryLink link)
        {
            TransferNetwork.Items.Remove(link.Inventory);
            if (link.Provider != null) DigitalLogistics.Manager.Unregister(link.Provider);
        }

        internal static void Clear()
        {
            foreach (var connection in active.Values) Unregister(connection.Link);
            active.Clear();
        }
    }
}
