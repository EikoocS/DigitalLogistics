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
            var expression = Expression.Excluding(excluded);
            long moved = 0;
            foreach (var openOffer in source.Provide(expression))
            {
                while (moved < max)
                {
                    using var offer = openOffer();
                    if (offer == null) break;
                    var receipt = target.Accept(offer, max - moved);
                    offer.Complete(receipt);
                    moved += receipt.Received;
                    if (receipt.Received <= 0)
                    {
                        excluded.Add(offer.Origin);
                        break;
                    }
                }
                if (moved >= max) break;
            }
            return moved;
        }
    }
}
