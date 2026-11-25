using System;

namespace DigitalLogistics.Storage.Transfers
{
    internal class TransferOffer<T> : IDisposable
    {
        private readonly Lazy<T> value;
        private readonly Func<long> available;
        private Action<TransferReceipt> complete;

        internal (object Storage, object Candidate) Origin { get; }
        internal long Available => complete == null ? 0 : available();
        internal T Value => complete != null ? value.Value : throw new ObjectDisposedException(nameof(TransferOffer<T>));

        internal TransferOffer((object Storage, object Candidate) origin, Func<long> available,
            Func<T> getValue, Action<TransferReceipt> complete)
        {
            Origin = origin;
            this.available = available;
            value = new Lazy<T>(getValue);
            this.complete = complete;
        }

        internal void Complete(TransferReceipt receipt)
        {
            var callback = complete;
            complete = null;
            callback?.Invoke(receipt);
        }

        public void Dispose() => Complete(default);
    }
}
