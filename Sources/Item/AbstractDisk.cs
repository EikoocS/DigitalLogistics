using System;
using System.Collections.Generic;
using DigitalLogistics.Item.Controller;
using UnityEngine;
using static RenderHandler.ColorPalette;

namespace DigitalLogistics.Item
{
    internal abstract class AbstractDisk : GameItemElement, Controllable<AbstractDiskController>
    {
        internal const int SideInCells = 2;

        private enum FillStatus { Green, Yellow, Red }

        private static readonly (string Key, int Capacity)[] Tiers =
        {
            ("64", 64), ("256", 256), ("1k", 1 * 1024), ("4k", 4 * 1024),
            ("16k", 16 * 1024), ("64k", 64 * 1024), ("256k", 256 * 1024), ("infinity", 0)
        };
        private readonly string tier;
        private FillStatus fillStatus;

        public AbstractDiskController Controller { get; protected set; }
        internal abstract string StorageType { get; }
        protected virtual string CapacityFormat => "N0";
        protected virtual string CapacityUnit => string.Empty;
        internal int Capacity { get; }
        private bool IsInfinite => Capacity == 0;
        internal bool IsResaleRestricted => Capacity > 1024;

        protected AbstractDisk(string itemId, string familyId, string tier, int capacity)
            : base(itemId, "Items/itematlas", "unknown")
        {
            Capacity = capacity;
            this.tier = tier;
            unitValue = capacity switch
            {
                0 => 0,
                64 => 200,
                256 => 750,
                _ => 12_000
            };
            string modId = DigitalLogistics.Instance.Manifest.ID;
            name = ModHelper.GetLocalized(modId, $"item.{familyId}.name", IsInfinite ? "∞" : tier);
            shortDescription = ModHelper.GetLocalized(modId, $"item.{familyId}.desc");
            flavorText = ModHelper.GetLocalized(modId, $"item.{familyId}.flavor");
            getItemSpriteModifierForItemFunc = item => ((AbstractDisk)item).GetAppearanceOverlays();
            SetSpriteAndShapeFromMod(modId, familyId).SetShape(new GridShapeBuilder().SetDataFill(SideInCells, SideInCells));
            ApplyResaleRestrictions();
            onLoaded += item =>
            {
                var disk = (AbstractDisk)item;
                disk.ApplyResaleRestrictions();
                disk.RefreshCapacityStatus();
            };
        }

        private void ApplyResaleRestrictions()
        {
            if (!IsResaleRestricted) return;
            EnableTag(TypeHelper.NOT_FOR_RESALE);
            EnableTag(VendingMachineHelper.VENDING_BLACKLISTED_TAG);
        }

        internal static void RegisterTiers(ModItemDirectory directory, string familyId,
            Func<string, string, int, GameItem> create)
        {
            foreach (var (tier, capacity) in Tiers)
            {
                string itemId = $"{familyId}_{tier}";
                directory.Add(itemId, () => create(itemId, tier, capacity));
            }
        }

        private List<ItemSpriteModifier> GetAppearanceOverlays()
        {
            var overlays = new List<ItemSpriteModifier>(IsInfinite ? 1 : 2);
            AddIndicators(overlays, "disk", Vector2.zero);
            return overlays;
        }

        internal void AddDriveOverlays(List<ItemSpriteModifier> overlays, Vector2 position)
        {
            overlays.Add(new ItemSpriteModifier(ResolveSpriteByName($"disk_overlay_{StorageType}"), position));
            AddIndicators(overlays, "disk_overlay", position);
        }

        private void AddIndicators(List<ItemSpriteModifier> overlays, string prefix, Vector2 position)
        {
            if (!IsInfinite)
            {
                string status = fillStatus switch
                {
                    FillStatus.Red => "red",
                    FillStatus.Yellow => "yellow",
                    _ => "green"
                };
                overlays.Add(new ItemSpriteModifier(ResolveSpriteByName($"{prefix}_status_{status}"), position, priority: 1));
            }
            overlays.Add(new ItemSpriteModifier(ResolveSpriteByName($"{prefix}_capacity_{tier}"), position, priority: 2));
        }

        private FillStatus GetFillStatus(double used)
        {
            double ratio = used / Capacity;
            return ratio >= 0.9 ? FillStatus.Red : ratio >= 0.75 ? FillStatus.Yellow : FillStatus.Green;
        }

        internal void RefreshCapacityStatus()
        {
            if (IsInfinite) return;
            var status = GetFillStatus(Controller.UsedCapacity);
            if (fillStatus == status) return;
            fillStatus = status;
            Validate();
            if (parentInventory?.GetParentItem() is StorageDrive drive) drive.Validate();
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (item is not AbstractDisk disk || disk.IsInfinite) return;

            var (customName, used, total) = disk.Controller.ReadCapacity();
            if (customName != null) builder.AddLine(customName);

            var color = disk.GetFillStatus(used) switch
            {
                FillStatus.Red => LightRed,
                FillStatus.Yellow => LightYellow,
                _ => LightGreen
            };
            builder.Add(used.ToString(disk.CapacityFormat), color)
                .AddLine($"/{total:N0}{disk.CapacityUnit}");
        }
    }
}
