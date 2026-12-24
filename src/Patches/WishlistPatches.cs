using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class WishlistPatches
{
    private static bool InPatch = false;

    public static void Enable()
    {
        new IsInWishlistPatch().Enable();
        new AreaDatasPatch().Enable();
        new RequirementsPatch().Enable();

        // The following are all to prevent non-FIR items that are auto-wishlisted for FIR hideout requirements
        new ItemSpecificationWishlistPatch().Enable();
        new TraderPurchaseWishlistItemPatch().Enable();
        new GridItemViewWishlistPatch().Enable();
    }

    // Everything that checks the wishlist comes here for items that aren't manually wishlisted
    public class IsInWishlistPatch : ModulePatch
    {
        public static Item ItemToCheck = null;

        private static bool? FiRRequired;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WishlistManager), nameof(WishlistManager.IsInHideoutQolWishlist));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InPatch = true;
        }

        [PatchPostfix]
        public static void Postfix(ref bool __result)
        {
            InPatch = false;

            var itemToCheck = ItemToCheck;
            ItemToCheck = null;

            if (!Settings.AutoWishlistCheckFiR.Value || itemToCheck == null || !__result)
            {
                return;
            }

            if (IsFiRRequired() && !itemToCheck.SpawnedInSession)
            {
                __result = false;
            }
        }

        private static bool IsFiRRequired()
        {
            if (!FiRRequired.HasValue)
            {
                var areaDatas = Singleton<HideoutRepresentation>.Instance?.AreaDatas?.ToManagedList() ?? [];

                // Find the first ItemRequirement and assume all the others are the same
                foreach (var areaData in areaDatas)
                {
                    var stages = areaData?.Template?.Stages?.ToManagedDictionary() ?? [];
                    foreach (var stage in stages.Values)
                    {
                        foreach (var requirement in stage.Requirements?.Data?.ToManagedList() ?? [])
                        {
                            // Not counting money, since that's never FIR
                            if (requirement is ItemRequirement itemRequirement && itemRequirement.Item is not Money)
                            {
                                FiRRequired = itemRequirement.IsSpawnedInSession;

                                Plugin.Instance.Logger.LogDebug($"UIFixes: Found item requirement with FiR = {FiRRequired.Value}");
                                return FiRRequired.Value;
                            }
                        }
                    }
                }

                Plugin.Instance.Logger.LogWarning("UIFixes: Failed to detect if hideout upgrades require FIR");
                FiRRequired = false; // False will cause the normal behavior, so fall back to that
            }

            return FiRRequired.Value;
        }
    }

    public class AreaDatasPatch : ModulePatch
    {
        // Every item in view checks the wishlist, so only do this once per frame
        private static Il2CppSystem.Collections.Generic.List<AreaData> VisibleAreas;
        private static int VisibleAreasFrame = -1;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(HideoutRepresentation), nameof(HideoutRepresentation.AreaDatas));
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppSystem.Collections.Generic.List<AreaData> __result)
        {
            if (!InPatch || Settings.AutoWishlistUpgrades.Value != AutoWishlistBehavior.Visible)
            {
                return;
            }

            if (VisibleAreasFrame != Time.frameCount)
            {
                VisibleAreas = __result.ToManagedList().Where(IsVisible).ToIl2CppList();
                VisibleAreasFrame = Time.frameCount;
            }

            __result = VisibleAreas;
        }

        // This logic copied from AreaWorldPanel.SetInfo(), which determines if the area icon is rendered in the hideout world
        private static bool IsVisible(AreaData data)
        {
            if (data.CurrentLevel < 1 && data.NextStage.Requirements.Data.ToManagedList().Any(r => r is AreaRequirement && !r.Fulfilled))
            {
                return false;
            }

            return data.Requirements.Data.ToManagedList().All(r => r.Fulfilled);
        }
    }

    public class RequirementsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WishlistManager), nameof(WishlistManager.IgnoreAreaWithUnfulfilledNonItemRequirement));
        }

        // The autowishlist feature will skip areas if there is an unfulfilled area or rep requirement
        [PatchPostfix]
        public static void Postfix(ref bool __result)
        {
            if (InPatch && Settings.AutoWishlistUpgrades.Value != AutoWishlistBehavior.Normal)
            {
                __result = false;
            }
        }
    }

    public class ItemSpecificationWishlistPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.Show));
        }

        [PatchPrefix]
        public static void Prefix(ItemContext itemContext)
        {
            IsInWishlistPatch.ItemToCheck = itemContext.Item;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }

    public class TraderPurchaseWishlistItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.TryShowWishlistPurchaseNotification));
        }

        [PatchPrefix]
        public static void Prefix(Item item)
        {
            IsInWishlistPatch.ItemToCheck = item;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }

    public class GridItemViewWishlistPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.NewGridItemView));
        }

        [PatchPrefix]
        public static void Prefix(Item item)
        {
            IsInWishlistPatch.ItemToCheck = item;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }
}
