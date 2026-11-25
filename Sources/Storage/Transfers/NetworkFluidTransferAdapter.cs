using System;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.Filtering;

namespace DigitalLogistics.Storage.Transfers
{
    internal sealed class NetworkFluidTransferAdapter : FluidTransferable
    {
        private readonly Func<IEnumerable<(FluidTransferable Adapter, int Priority, CachedItemExpression Filter)>> members;

        internal NetworkFluidTransferAdapter(
            Func<IEnumerable<(FluidTransferable Adapter, int Priority, CachedItemExpression Filter)>> members) =>
            this.members = members;

        public bool CanProvide(TransferExpression<GameFluid> expression) =>
            members().Any(member => member.Adapter.CanProvide(expression.And(member.Filter)));

        public TransferOffer<GameFluid> Provide(TransferExpression<GameFluid> expression)
        {
            foreach (var (adapter, _, filter) in members().OrderByDescending(member => member.Priority))
                if (adapter.Provide(expression.And(filter)) is { } offer) return offer;
            return null;
        }

        public bool CanAccept(TransferOffer<GameFluid> offer) =>
            members().Any(member => member.Adapter.CanAccept(offer));

        public TransferReceipt Accept(TransferOffer<GameFluid> offer, long? max = null)
        {
            foreach (var (adapter, _, filter) in members().OrderByDescending(member => member.Priority))
            {
                if (!FluidTransferOperations.Matches(offer, new TransferExpression<GameFluid>(filter))) continue;
                var receipt = adapter.Accept(offer, max);
                if (receipt.Consumed > 0) return receipt;
            }
            return default;
        }
    }
}
