using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// The game itself can load revolvers and barrel-only weapons from the menu, but it doesn't show the option on weapons.
// Weapons with other internal magazines need all of this.
public static class InternalMagPatches
{
    private static bool InLoadAmmoByType = false;

    public static void Enable()
    {
        new InternalReloadApplyItemPatch().Enable();
        new IsLoadAmmoByTypePatch().Enable();

        new AddLoadAmmoPatch().Enable();
        new LoadAmmoIsActivePatch().Enable();
        new LoadAmmoIsInteractivePatch().Enable();
        new LoadAmmoSubInteractionsPatch().Enable();

        new UnloadChamberTooPatch().Enable();
    }

    // The magazine inside the weapon, if ammo can be loaded into it there. The game takes care of revolvers.
    private static Magazine GetInternalMagazine(Weapon weapon)
    {
        if (weapon == null || !weapon.SupportsInternalReload)
        {
            return null;
        }

        Magazine magazine = weapon.GetCurrentMagazine();
        return magazine is CylinderMagazine ? null : magazine;
    }

    public class InternalReloadApplyItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Magazine), nameof(Magazine.ApplyItem));
        }

        [PatchPrefix]
        public static bool Prefix(Magazine __instance, ItemController itemController, Item item, int count, bool simulate, ref OperationResult __result)
        {
            if (InLoadAmmoByType && item is Ammo ammo)
            {
                __result = __instance.ApplyWithoutRestrictions(itemController, ammo, count, simulate);
                return false;
            }

            return true;
        }
    }

    public class IsLoadAmmoByTypePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.LoadAmmoByType));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InLoadAmmoByType = true;
        }

        [PatchPostfix]
        public static async void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            // Unlike awaiting the task itself, this doesn't throw
            await Task.WhenAny(__result.AsManaged());
            InLoadAmmoByType = false;
        }
    }

    public class AddLoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredPropertyGetter(typeof(Weapon), nameof(Weapon.ItemInteractionButtons));
        }

        [PatchPostfix]
        public static void Postfix(Weapon __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> __result)
        {
            Weapon.EReloadMode reloadMode = __instance.ReloadMode;
            if (reloadMode == Weapon.EReloadMode.ExternalMagazine)
            {
                return;
            }

            List<EItemInfoButton> buttons = [.. __result];

            if (Settings.LoadAmmoOnInternalMags.Value && !Plugin.InRaid())
            {
                buttons.Add(EItemInfoButton.LoadAmmo);
            }

            // Also hide permanently disabled load/reload buttons
            if (reloadMode != Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport && !Settings.ShowReloadOnInternalMags.Value)
            {
                buttons.RemoveAll(b => b is EItemInfoButton.Reload or EItemInfoButton.Load);
            }

            __result = buttons.ToIl2CppList();
        }
    }

    public class LoadAmmoIsActivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagBuildsStorage), nameof(MagBuildsStorage.TryFindPresetSource));
        }

        [PatchPrefix]
        public static bool Prefix(Item selectedItem, ref Option<Item> __result)
        {
            if (!Settings.LoadAmmoOnInternalMags.Value)
            {
                return true;
            }

            // Presets don't work on cylinders, GetInternalMagazine skips them as well
            Magazine magazine = selectedItem is Weapon weapon ? GetInternalMagazine(weapon) : selectedItem as Magazine;
            if (magazine is null or CylinderMagazine)
            {
                return true;
            }

            __result = magazine;
            return false;
        }
    }

    public class LoadAmmoIsInteractivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));
        }

        [PatchPrefix]
        public static bool Prefix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (button != EItemInfoButton.LoadAmmo)
            {
                return true;
            }

            Magazine magazine = GetInternalMagazine(__instance.Weapon);
            if (magazine == null)
            {
                return true;
            }

            if (__instance.PlayerBusy)
            {
                __result = new FailedResult("Inventory/PlayerIsBusy", 0);
            }
            else if (magazine.Cartridges.Count >= magazine.Cartridges.MaxCount)
            {
                __result = new FailedResult("InventoryError/You can't load ammo into this item", 0);
            }
            else
            {
                __result = SuccessfulResult.New;
            }

            return false;
        }
    }

    public class LoadAmmoSubInteractionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(BaseInventoryItemContextInteractions), nameof(BaseInventoryItemContextInteractions.CreateSubInteractions));
        }

        [PatchPrefix]
        public static bool Prefix(BaseInventoryItemContextInteractions __instance, EItemInfoButton parentInteraction, ISubInteractionsWrapper subInteractionsWrapper)
        {
            if (parentInteraction != EItemInfoButton.LoadAmmo)
            {
                return true;
            }

            Magazine magazine = GetInternalMagazine(__instance.ItemContext.Item as Weapon);
            if (magazine == null)
            {
                return true;
            }

            subInteractionsWrapper.SetSubInteractions(new LoadMagContextInteractions(magazine, __instance.ItemContext, __instance.ItemUiContext));
            return false;
        }
    }

    public class UnloadChamberTooPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.UnloadAmmo));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance, ItemContext itemContext)
        {
            if (itemContext.Item is not Weapon weapon || !weapon.SupportsInternalReload)
            {
                return;
            }

            var chamber = weapon.FirstLoadedChamberSlot;
            if (chamber == null || chamber.ContainedItem == null)
            {
                return;
            }

            var equipmentBlocked = itemContext.ViewType == EItemViewType.InventoryDuringMatching;

            __instance.WaitOneFrame(Il2CppHelper.Once(() =>
            {
                List<Slot> chambers = [chamber];
                __instance._inventoryController.UnloadSlots(chambers.ToIl2CppList(), equipmentBlocked).HandleExceptions();
            }));
        }
    }
}
