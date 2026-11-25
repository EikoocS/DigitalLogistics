using System;
using DigitalLogistics.Storage.Items;

namespace DigitalLogistics.Storage.Transfers
{
    internal class ItemTransferOffer : TransferOffer<GameItem>
    {
        private readonly Lazy<StorageOutput> output;

        internal ItemTransferOffer((object Storage, object Candidate) origin, Func<long> available,
            Func<ItemInstanceLease> open, Action<long> commit = null)
            : this(origin, available, new Lazy<StorageOutput>(() => new StorageOutput(open())), commit) { }

        private ItemTransferOffer((object Storage, object Candidate) origin, Func<long> available,
            Lazy<StorageOutput> output, Action<long> commit)
            : base(origin, available, () => output.Value.Item, result =>
            {
                try { if (result.Consumed > 0) commit?.Invoke(result.Consumed); }
                finally { if (output.IsValueCreated) output.Value.Dispose(); }
            }) => this.output = output;

        internal StorageOutput Output => output.Value;

        internal int GetAmount(long? max) =>
            (int)Math.Clamp(Math.Min(Available, max ?? long.MaxValue), 0, int.MaxValue);

        internal virtual bool Matches(TransferExpression<GameItem> expression) =>
            expression.MatchesItem(() => new PhysicalItem(Value)) && expression.MatchesValue(() => Value);
    }
}
