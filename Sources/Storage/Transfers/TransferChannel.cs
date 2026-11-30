using System;
using System.Collections.Generic;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class TransferChannel<T>
    {
        private readonly Transferable<T> source;
        private readonly Transferable<T> target;
        internal TransferExpression<T> Expression { get; set; }

        internal TransferChannel(Transferable<T> source, Transferable<T> target,
            TransferExpression<T> expression = default) =>
            (this.source, this.target, Expression) = (source, target, expression);

        internal long Transfer(long max)
        {
            if (max <= 0 || ReferenceEquals(source, target)) return 0;
            var excluded = new HashSet<(object Storage, object Candidate)>();
            return TransferOffers(target, source.Provide(Expression.Excluding(excluded)), max, excluded);
        }

        internal static long TransferOffers(Transferable<T> target, IEnumerable<Func<TransferOffer<T>>> candidates,
            long max, ISet<(object Storage, object Candidate)> excluded = null)
        {
            if (max <= 0) return 0;
            long moved = 0;
            foreach (var openOffer in candidates)
            {
                while (moved < max)
                {
                    using var offer = openOffer();
                    if (offer == null) break;
                    var receipt = target.Accept(offer, max - moved);
                    offer.Complete(receipt);
                    if (receipt.Received <= 0)
                    {
                        excluded?.Add(offer.Origin);
                        break;
                    }
                    moved += receipt.Received;
                }
                if (moved >= max) break;
            }
            return moved;
        }

        internal static long TransferUpToConsumed(TransferGroup<T> source, TransferGroup<T> target,
            TransferExpression<T> expression, long max, Func<bool> canContinue = null)
        {
            if (max <= 0 || ReferenceEquals(source, target)) return 0;
            long moved = 0;
            foreach (var openOffer in source.Provide(expression))
                foreach (var member in target.OrderedMembers())
                {
                    if (canContinue?.Invoke() == false) return moved;
                    using var offer = openOffer();
                    if (offer == null) break;
                    var receipt = target.Accept(member, offer, max - moved);
                    offer.Complete(receipt);
                    moved += receipt.Consumed;
                    if (moved >= max) return moved;
                }
            return moved;
        }
    }
}
