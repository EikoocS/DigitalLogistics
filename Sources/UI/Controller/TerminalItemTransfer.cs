using System;
using System.Collections.Generic;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Transfers;

namespace DigitalLogistics.UI.Controller
{
    internal static class TerminalItemTransfer
    {
        internal static int? TryPlace(CachedItem source, Func<GameItem, SlotMarker> findSlot, Action<int> refresh)
        {
            using var offer = (source as IStoredItem)?.OpenOffer();
            if (offer == null || offer.Available <= 0 || !ItemTransferable.CanMove(offer.Value)) return null;

            var slot = findSlot(offer.Value);
            if (slot == null || ItemPinHelper.IsPinned(slot.targetItem)) return null;
            int? placed = null;
            TrackChanges(source.UniqueId, refresh, () =>
            {
                int moved = offer.TryPlace(slot, 1);
                if (moved <= 0) return false;
                offer.Complete(TransferReceipt.Moved(moved));
                placed = (slot.targetItem ?? slot.item).GetUniqueID();
                return true;
            });
            return placed;
        }

        internal static void TryInput(GameItem item, int amount, Action<int> refresh)
        {
            int limit = amount < 0 ? item.MaxNumRemove() : amount;
            TrackChanges(item.GetUniqueID(), refresh, () => TransferChannel<GameItem>.TransferOffers(
                TransferNetwork.Items.Port, new Func<TransferOffer<GameItem>>[] { () => ItemTransferOffer.ForPhysical(item) },
                limit) > 0);
        }

        private static void TrackChanges(int sourceId, Action<int> refresh, Func<bool> transfer)
        {
            var manager = DigitalLogistics.Manager;
            var changed = new HashSet<int> { sourceId };
            manager.ItemChanged += OnChanged;
            bool moved;
            try { moved = transfer(); }
            finally { manager.ItemChanged -= OnChanged; }

            if (moved)
                foreach (int id in changed) refresh(id);

            void OnChanged(int id) => changed.Add(id);
        }
    }
}
