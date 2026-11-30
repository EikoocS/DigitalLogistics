using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Filtering;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class TransferGroup<T> : Transferable<T>
    {
        private readonly Func<IEnumerable<TransferMember<T>>> members;
        private readonly Func<TransferOffer<T>, TransferExpression<T>, bool> matches;

        internal TransferGroup(Func<IEnumerable<TransferMember<T>>> members,
            Func<TransferOffer<T>, TransferExpression<T>, bool> matches) =>
            (this.members, this.matches) = (members, matches);

        internal IEnumerable<TransferMember<T>> OrderedMembers() =>
            members().OrderByDescending(member => member.Priority);

        public bool CanProvide(TransferExpression<T> expression) =>
            members().Any(member => member.Storage.CanProvide(expression.And(member.Filter)));

        public IEnumerable<Func<TransferOffer<T>>> Provide(TransferExpression<T> expression) =>
            OrderedMembers().SelectMany(member => member.Storage.Provide(expression.And(member.Filter)));

        public bool CanAccept(TransferOffer<T> offer) => members().Any(member =>
            offer.Available > 0 && matches(offer, new TransferExpression<T>(member.Filter)) && member.Storage.CanAccept(offer));

        public TransferReceipt Accept(TransferOffer<T> offer, long? max = null)
        {
            if (offer.Available <= 0) return default;
            foreach (var member in OrderedMembers())
            {
                var receipt = Accept(member, offer, max);
                if (receipt.Consumed > 0) return receipt;
            }
            return default;
        }

        internal TransferReceipt Accept(TransferMember<T> member, TransferOffer<T> offer, long? max) =>
            offer.Available > 0 && matches(offer, new TransferExpression<T>(member.Filter))
                ? member.Storage.Accept(offer, max) : default;
    }

    internal readonly struct TransferMember<T>
    {
        internal Transferable<T> Storage { get; }
        internal int Priority { get; }
        internal CachedItemExpression Filter { get; }

        internal TransferMember(Transferable<T> storage, int priority = 0, CachedItemExpression filter = null) =>
            (Storage, Priority, Filter) = (storage, priority, filter);
    }
}
