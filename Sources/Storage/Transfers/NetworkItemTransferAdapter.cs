using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Filtering;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class NetworkItemTransferAdapter : ItemTransferable
    {
        private readonly Func<IEnumerable<(ItemTransferable Adapter, int Priority, CachedItemExpression Filter)>> members;

        internal NetworkItemTransferAdapter(
            Func<IEnumerable<(ItemTransferable Adapter, int Priority, CachedItemExpression Filter)>> members) =>
            this.members = members;

        public bool CanProvide(TransferExpression<GameItem> expression) =>
            members().Any(member => member.Adapter.CanProvide(expression.And(member.Filter)));

        public TransferOffer<GameItem> Provide(TransferExpression<GameItem> expression)
        {
            foreach (var (adapter, _, filter) in members().OrderByDescending(member => member.Priority))
                if (adapter.Provide(expression.And(filter)) is { } offer) return offer;
            return null;
        }

        public bool CanAccept(TransferOffer<GameItem> offer) =>
            members().Any(member => member.Adapter.CanAccept(offer));

        public TransferReceipt Accept(TransferOffer<GameItem> offer, long? max = null)
        {
            if (offer is not ItemTransferOffer itemOffer) return default;
            foreach (var (adapter, _, filter) in members().OrderByDescending(member => member.Priority))
            {
                if (!itemOffer.Matches(new TransferExpression<GameItem>(filter))) continue;
                var receipt = adapter.Accept(offer, max);
                if (receipt.Consumed > 0) return receipt;
            }
            return default;
        }
    }
}
