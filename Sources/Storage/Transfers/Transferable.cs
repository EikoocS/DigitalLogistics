using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using DigitalLogistics.Filtering;
using DigitalLogistics.Item;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal interface Transferable<T>
    {
        bool CanProvide(TransferExpression<T> expression);
        bool CanAccept(TransferOffer<T> offer);
        IEnumerable<Func<TransferOffer<T>>> Provide(TransferExpression<T> expression);
        TransferReceipt Accept(TransferOffer<T> offer, long? max = null);
    }

    internal interface ItemTransferable : Transferable<GameItem>
    {
        internal static bool CanMove(GameItem item) => item is GameItemElement element && !element.IsDestroyed()
            && !ItemPinHelper.IsPinned(item) && item.unitCount > 0 && (item.parentInventory == null || item.MayRemove())
            && item.MaxNumRemove() > 0 && !ItemMovementProtection.ContainsEnabledDevice(item);
    }

    internal interface EnergyTransferable : Transferable<GameEnergy> { }

    internal readonly struct TransferReceipt
    {
        internal long Consumed { get; }
        internal long Received { get; }

        internal TransferReceipt(long consumed, long received) => (Consumed, Received) = (consumed, received);
        internal static TransferReceipt Moved(long amount) => new(amount, amount);
    }

    internal readonly struct TransferExpression<T>
    {
        private readonly CachedItemExpression itemFilter;
        private readonly Predicate<T> valueFilter;
        private readonly Predicate<string> identifierFilter;
        private readonly ISet<(object Storage, object Candidate)> excluded;

        internal TransferExpression(CachedItemExpression itemFilter, Predicate<string> identifierFilter = null)
            : this(itemFilter, null, identifierFilter, null) { }
        internal TransferExpression(Predicate<T> valueFilter) : this(null, valueFilter, null, null) { }

        private TransferExpression(CachedItemExpression itemFilter, Predicate<T> valueFilter, Predicate<string> identifierFilter,
            ISet<(object Storage, object Candidate)> excluded) =>
            (this.itemFilter, this.valueFilter, this.identifierFilter, this.excluded) =
            (itemFilter, valueFilter, identifierFilter, excluded);

        internal bool CanMatch => itemFilter?.Tree.Body is not ConstantExpression { Value: false };
        internal bool Allows((object Storage, object Candidate) origin) => excluded?.Contains(origin) != true;
        internal bool MatchesIdentifier(Func<string> read) => identifierFilter == null || identifierFilter(read());
        internal bool MatchesItem(Func<CachedItem> read) => itemFilter == null
            || (itemFilter.Tree.Body is ConstantExpression { Value: bool match } ? match
                : read != null && itemFilter.Evaluate(read()));
        internal bool MatchesValue(Func<T> read) => valueFilter == null || valueFilter(read());

        internal TransferExpression<T> And(CachedItemExpression filter) =>
            filter == null || filter.Tree.Body is ConstantExpression { Value: true } ? this
                : new(itemFilter == null ? filter : itemFilter.And(filter), valueFilter, identifierFilter, excluded);

        internal TransferExpression<T> Excluding(ISet<(object Storage, object Candidate)> origins) =>
            new(itemFilter, valueFilter, identifierFilter, origins);
    }
}
