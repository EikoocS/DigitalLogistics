using DigitalLogistics.Buses;
using System.Collections.Generic;
using System.Linq;
using DigitalLogistics.UI.Buses;

namespace DigitalLogistics.Item.Controller
{
    internal abstract class AbstractBusController : Controller<AbstractBus>
    {
        public AbstractBus Item { get; }
        protected GameInventory Parent { get; private set; }
        protected bool IsInternal => GetMode(Item) == BusMode.Internal;
        internal bool Disabled => GetMode(Item) == BusMode.Disabled;
        internal bool CanExecute => !Disabled && HasLinks && !ItemAccess.IsBlocked(Item);
        protected abstract bool HasLinks { get; }
        internal abstract IEnumerable<object> Configurations { get; }

        protected AbstractBusController(AbstractBus item) => Item = item;

        internal static BusMode GetMode(GameItem item) => BusConfigurationStore.FindGlobal(item)?.Mode ?? BusMode.External;
        internal BusMode Mode => GetMode(Item);

        internal void Toggle()
        {
            var settings = BusConfigurationStore.GetGlobal(Item);
            settings.Mode = settings.Mode switch
            {
                BusMode.External => BusMode.Internal,
                BusMode.Internal => BusMode.Disabled,
                _ => BusMode.External
            };
            Item.UpdateAppearance();
            Refresh();
        }

        internal void Connect(GameInventory inventory)
        {
            if (!DigitalLogistics.Instance.Enabled || SaveManager.IsDecoding) return;
            Disconnect();
            Parent = inventory;
            BusRuntime.Attach(this);
            Parent.onSlotAddItemEndFunc += OnInventoryChanged;
            Parent.onSlotRemoveItemEndFunc += OnInventoryChanged;
            Refresh();
        }

        internal void Disconnect()
        {
            if (Parent != null)
            {
                Parent.onSlotAddItemEndFunc -= OnInventoryChanged;
                Parent.onSlotRemoveItemEndFunc -= OnInventoryChanged;
                ClearLinks();
                Parent = null;
                BusRuntime.Detach(this);
            }
            Item.RefreshWindowState();
            BusUI.RefreshConnections(Item);
        }

        internal void Refresh()
        {
            if (SaveManager.IsDecoding) return;
            Item.RefreshWindowState();
            UpdateLinks(GetTargets().ToArray());
            BusUI.RefreshConnections(Item);
        }

        private IEnumerable<GameItem> GetTargets()
        {
            if (Disabled || Parent == null || ItemAccess.IsBlocked(Item)) yield break;
            if (IsInternal)
            {
                var owner = GraphUtils.FindParentType<GameItem>(Parent);
                if (owner != null && !ItemAccess.IsBlocked(owner)) yield return owner;
                yield break;
            }
            if (!(Parent is GameGridInventory) && !(Parent is GameGridScrollableInventory)) yield break;
            var shape = Item.modifiedShape;
            foreach (var target in Parent.childItems)
            {
                if (ReferenceEquals(target, Item) || ItemAccess.IsBlocked(target) || !CanTargetExternal(target)) continue;
                for (int column = 0; column < shape.width; column++)
                {
                    var (x, y) = shape.ForwardTransform(column, -1);
                    if (!target.modifiedShape.Intersects(x, y)) continue;
                    yield return target;
                    break;
                }
            }
        }

        private void OnInventoryChanged(GameItem item, GameInventory inventory, SlotMarker slot) => Refresh();
        protected virtual bool CanTargetExternal(GameItem target) => target.contentWindow != null;
        protected abstract void UpdateLinks(IEnumerable<GameItem> targets);
        protected abstract void ClearLinks();
    }
}
