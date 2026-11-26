using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Item;

namespace DigitalLogistics.Hoppers
{
    internal static class HopperSession
    {
        private static readonly HashSet<AbstractHopper> attached = new();
        internal static bool Loading { get; private set; }

        internal static void BeginLoad() => Loading = true;

        internal static void FinishLoad()
        {
            Loading = false;
            foreach (var hopper in attached) hopper.Controller.RefreshLinks();
        }

        internal static void Attach(AbstractHopper hopper) => attached.Add(hopper);
        internal static void Detach(AbstractHopper hopper) => attached.Remove(hopper);

        internal static void Save()
        {
            foreach (var hopper in attached)
            {
                hopper.Controller.RefreshLinks();
                hopper.Controller.Configuration.Save(hopper);
            }
        }

        internal static void Clear()
        {
            foreach (var hopper in attached.ToArray()) hopper.Controller.Disconnect();
            Loading = false;
        }
    }
}
