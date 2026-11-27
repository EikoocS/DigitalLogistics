using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;
using DigitalLogistics.Item.Controller;
using DigitalLogistics.Storage.Disk;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Storage
{
    internal static class FluidProviderRegistry
    {
        internal sealed class Link
        {
            internal object Identity;
            internal string Key;
            internal string Name;
            internal FluidStorageProvider Provider;
            internal readonly List<GameItem> Owners = new();
        }

        private static readonly Dictionary<object, Link> links = new();

        internal static Link Acquire(GameItem item)
        {
            if (ItemAccess.IsBlocked(item)) return null;
            return Acquire(item, item, "fluid:" + item.GetUniqueID(), item.GetDisplayName(preferCustomName: true),
                link => new ContainerStorageProvider(item, link.Name));
        }

        internal static Link AcquireDisk(FluidDiskController controller, Guid id, FluidDiskData data)
        {
            var disk = (FluidDisk)controller.Item;
            var name = string.IsNullOrWhiteSpace(data.Name) ? controller.DiskName : data.Name;
            return Acquire(disk, id, $"fluid.disk:{id:D}", name, link => new FluidDiskStorageProvider(id, data, disk,
                link.Name,
                () => link.Owners.Any(owner => !ItemAccess.IsPinnedOrBlocked(owner))));
        }

        private static Link Acquire(GameItem item, object identity, string key, string name,
            Func<Link, FluidStorageProvider> create)
        {
            if (links.TryGetValue(identity, out var existing))
            {
                existing.Owners.Add(item);
                return existing;
            }
            var link = new Link
            {
                Identity = identity,
                Key = key,
                Name = name
            };
            link.Owners.Add(item);
            link.Provider = create(link);
            links.Add(identity, link);
            return link;
        }

        internal static void Release(Link link, GameItem owner)
        {
            link.Owners.Remove(owner);
            if (link.Owners.Count != 0) return;
            links.Remove(link.Identity);
            link.Provider.Dispose();
        }

        internal static void Clear()
        {
            foreach (var link in links.Values) link.Provider.Dispose();
            links.Clear();
        }
    }
}
