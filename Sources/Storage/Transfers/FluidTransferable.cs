using System;
using System.Linq;

namespace DigitalLogistics.Storage.Transfers
{
    internal interface FluidTransferable : Transferable<GameFluid>
    {
        internal static int[] SplitProportionally(long[] parts, long total, int amount)
        {
            if (total <= int.MaxValue)
                return WaterHelper.SplitProportionally(Array.ConvertAll(parts, part => (int)part), amount);

            var split = new int[parts.Length];
            var remainders = new long[parts.Length];
            int remaining = amount;
            for (int i = 0; i < parts.Length; i++)
            {
                decimal product = (decimal)parts[i] * amount;
                long remainder = (long)(product % total);
                split[i] = (int)((product - remainder) / total);
                remainders[i] = remainder;
                remaining -= split[i];
            }

            foreach (int index in Enumerable.Range(0, parts.Length).Where(i => remainders[i] > 0)
                .OrderByDescending(i => remainders[i]).ThenByDescending(i => parts[i]).Take(remaining))
                split[index]++;
            return split;
        }
    }
}
