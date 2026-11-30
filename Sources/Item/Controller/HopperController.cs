using System;
using System.Linq;
using DigitalLogistics.Hoppers;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Transfers;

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
        private TransferChannel<GameItem> itemChannel;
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
                inventory => InventoryLinkRegistry.GetPanel(inventory)?.role != "note").ToArray();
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
            else
                itemChannel = new TransferChannel<GameItem>(new InventoryItemTransferAdapter(Input.Inventory),
                    new InventoryItemTransferAdapter(Output.Inventory));
            polling = LogisticsScheduler.Register(Item, TransferDirection.Local, IsFluid, () => Enabled,
                () => CanTransfer, TryTransfer);
        }

        private void ClearLinks()
        {
            polling?.Dispose();
            polling = null;
            itemChannel = null;
            fluidSource = fluidTarget = null;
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
            var connection = polling;
            itemChannel.Expression = new TransferExpression<GameItem>(item => polling == connection
                && item is not AbstractHopper && !AbstractBus.IsBus(item)).And(Configuration.GetExpression());
            return (int)itemChannel.Transfer(limit);
        }

        private int TransferFluid(int limit)
        {
            var connection = polling;
            var sources = fluidSource.GetTransfers();
            var targets = fluidTarget.GetTransfers();
            return (int)TransferChannel<GameFluid>.TransferUpToConsumed(
                TransferNetwork.Fluids.ForMembers(() => sources.Select(entry => entry.Member)),
                TransferNetwork.Fluids.ForMembers(() => targets.Select(entry => entry.Member)),
                new TransferExpression<GameFluid>(Configuration.GetExpression()), limit, () => polling == connection);
        }
    }
}
