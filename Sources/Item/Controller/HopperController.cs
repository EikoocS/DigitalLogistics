using System;
using System.Linq;
using DigitalLogistics.Hoppers;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Storage.Providers;

namespace DigitalLogistics.Item.Controller
{
    internal sealed class HopperController : Controller<AbstractHopper>
    {
        public AbstractHopper Item { get; }
        private bool IsFluid => Item.IsFluid;
        internal bool Enabled => !Configuration.Disabled;
        internal HopperConfiguration Configuration { get; private set; } = new();
        internal HopperPort Input { get; } = new();
        internal HopperPort Output { get; } = new();

        private GameInventory parent;
        private LogisticsScheduler.Binding polling;
        private FluidEndpoint fluidSource;
        private FluidEndpoint fluidTarget;
        private bool restoreSelection;
        private bool transferring;

        internal bool CanTransfer => LogisticsScheduler.Available && !transferring && parent != null && polling != null
            && !Configuration.Disabled && Input.Available && Output.Available && !ItemAccess.IsBlocked(Item)
            && (Input.Target != Output.Target || Input.Inventory != Output.Inventory);

        internal HopperController(AbstractHopper item) => Item = item;

        internal void Load()
        {
            Configuration = HopperConfiguration.Load(Item);
            restoreSelection = true;
            Item.UpdateAppearance();
            if (Item.parentInventory != null) Connect(Item.parentInventory);
        }

        internal void Activate()
        {
            RefreshLinks();
            TryTransfer(IsFluid ? DigitalLogistics.Instance.Settings.MaxContinuousFluidVolumeUL.Value
                : DigitalLogistics.Instance.Settings.MaxContinuousItemTransfers.Value);
        }

        internal void Toggle()
        {
            Configuration.Disabled = !Configuration.Disabled;
            Item.UpdateAppearance();
            RefreshLinks(force: true);
        }

        internal void Connect(GameInventory inventory)
        {
            if (!DigitalLogistics.Instance.Enabled || SaveManager.IsDecoding) return;
            Disconnect();
            parent = inventory;
            HopperSession.Attach(Item);
            parent.onSlotAddItemEndFunc += OnParentChanged;
            parent.onSlotRemoveItemEndFunc += OnParentChanged;
            RefreshLinks();
        }

        internal void Disconnect()
        {
            if (parent == null) return;
            parent.onSlotAddItemEndFunc -= OnParentChanged;
            parent.onSlotRemoveItemEndFunc -= OnParentChanged;
            parent = null;
            HopperSession.Detach(Item);
            ClearLinks();
            Input.Update(null, Array.Empty<GameInventory>());
            Output.Update(null, Array.Empty<GameInventory>());
            Item.RefreshWindow();
        }

        private void OnParentChanged(GameItem _, GameInventory __, SlotMarker ___) => RefreshLinks();

        internal void RefreshLinks(bool force = false)
        {
            if (HopperSession.Loading || SaveManager.IsDecoding) return;
            var (input, output) = FindTargets();
            bool changed = Input.Update(input, GetSlots(input));
            changed |= Output.Update(output, GetSlots(output));
            if (restoreSelection)
            {
                Input.Select(Configuration.InputIndex);
                Output.Select(Configuration.OutputIndex);
                restoreSelection = false;
                changed = true;
            }
            if (!changed && !force) return;
            Rebind();
            Item.RefreshWindow();
        }

        private (GameItem Input, GameItem Output) FindTargets()
        {
            if (!(parent is GameGridInventory || parent is GameGridScrollableInventory)) return (null, null);
            var (inputX, inputY) = Item.modifiedShape.ForwardTransform(-1, 0);
            var (outputX, outputY) = Item.modifiedShape.ForwardTransform(Item.modifiedShape.width, 0);
            GameItem input = null;
            GameItem output = null;
            foreach (var target in parent.childItems)
            {
                if (target == Item || target is AbstractDisk or AbstractHopper) continue;
                if (input == null && target.modifiedShape.Intersects(inputX, inputY)) input = target;
                if (output == null && target.modifiedShape.Intersects(outputX, outputY)) output = target;
                if (input != null && output != null) break;
            }
            return (input, output);
        }

        private GameInventory[] GetSlots(GameItem target)
        {
            if (IsFluid && FluidEndpoint.IsContainer(target)) return new GameInventory[] { null };
            return GraphUtils.FindChildrenType<GameInventory>(target?.contentWindow,
                inventory => InventoryStorageProvider.GetPanel(inventory)?.role != "note").ToArray();
        }

        internal void SelectSlot(HopperPort port, int index)
        {
            if (index == port.Index) return;
            port.Select(index);
            Rebind();
        }

        private void Rebind()
        {
            ClearLinks();
            if (Configuration.Disabled || Input.Index < 0 || Output.Index < 0
                || Input.Target == Output.Target && Input.Inventory == Output.Inventory) return;
            if (IsFluid)
            {
                fluidSource = new FluidEndpoint(Input.Target, Input.Inventory);
                fluidTarget = new FluidEndpoint(Output.Target, Output.Inventory);
            }
            polling = LogisticsScheduler.Register(Item, TransferDirection.Local, IsFluid, () => Enabled,
                () => CanTransfer, TryTransfer);
        }

        private void ClearLinks()
        {
            polling?.Dispose();
            polling = null;
            if (fluidSource != null)
            {
                fluidSource.Dispose();
                fluidTarget.Dispose();
                fluidSource = fluidTarget = null;
            }
        }

        internal void SetFilter(string filter)
        {
            Configuration.Filter = filter;
            LogisticsScheduler.Refresh(Item);
        }

        private int TryTransfer(int limit)
        {
            if (!CanTransfer || limit <= 0) return 0;
            transferring = true;
            try { return IsFluid ? TransferFluid(limit) : TransferItems(limit); }
            finally { transferring = false; }
        }

        private int TransferItems(int limit)
        {
            int remaining = limit;
            var expression = Configuration.GetExpression();
            var inventory = Input.Inventory;
            var target = Output.Inventory;
            var connection = polling;
            foreach (var item in inventory.childItems.ToArray())
            {
                if (remaining <= 0 || polling != connection) break;
                if (item.parentInventory != inventory || item is AbstractHopper || AbstractBus.IsBus(item)
                    || ItemAccess.IsPinnedOrBlocked(item)) continue;
                if (!expression.Evaluate(new PhysicalItem(item))) continue;
                while (remaining > 0 && polling == connection && item.parentInventory == inventory)
                {
                    int moved = StorageTransfer.TryMoveToInventory(item, target, remaining);
                    if (moved == 0) break;
                    remaining -= moved;
                }
            }
            return limit - remaining;
        }

        private int TransferFluid(int limit)
        {
            fluidSource.Refresh();
            fluidTarget.Refresh();
            int remaining = limit;
            var expression = Configuration.GetExpression();
            var targets = fluidTarget.Providers.ToArray();
            var connection = polling;
            foreach (var source in fluidSource.Providers.ToArray())
                foreach (var target in targets)
                {
                    if (remaining <= 0 || polling != connection) return limit - remaining;
                    if (source.Available && expression.Evaluate(source.Content))
                        remaining -= FluidTransfer.Transfer(source, target, remaining, applyTargetFilter: false).RemovedUL;
                }
            return limit - remaining;
        }
    }
}
