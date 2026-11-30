using System;
using System.Collections.Generic;
using System.Linq;

namespace DigitalLogistics.Storage.Transfers
{
    internal static class TransferNetwork
    {
        internal static TransferNetwork<GameItem> Items { get; } = new(ItemTransferOffer.Matches);
        internal static TransferNetwork<GameFluid> Fluids { get; } = new(FluidTransferOperations.Matches);
    }

    internal sealed class TransferNetwork<T>
    {
        private readonly Dictionary<object, TransferMember<T>> members = new();
        private readonly Func<TransferOffer<T>, TransferExpression<T>, bool> matches;
        internal TransferGroup<T> Port { get; }

        internal TransferNetwork(Func<TransferOffer<T>, TransferExpression<T>, bool> matches)
        {
            this.matches = matches;
            Port = ForMembers(() => members.Values);
        }

        internal TransferGroup<T> ForMembers(Func<IEnumerable<TransferMember<T>>> endpoints) => new(endpoints, matches);
        internal TransferGroup<T> Excluding(Predicate<object> excluded) =>
            ForMembers(() => members.Where(entry => !excluded(entry.Key)).Select(entry => entry.Value));

        internal void Set(object key, TransferMember<T> member) => members[key] = member;
        internal void Remove(object key) => members.Remove(key);
        internal void Clear() => members.Clear();
    }
}
