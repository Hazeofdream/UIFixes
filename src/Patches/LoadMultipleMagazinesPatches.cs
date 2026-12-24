using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class LoadMultipleMagazinesPatches
{
    public static void Enable()
    {
        new CompatibleAmmoPatch().Enable();
        new LoadAmmoPatch().Enable();
        new FilterMagPresetsPatch().Enable();
        new LoadPresetPatch().Enable();
    }

    private static IEnumerable<Magazine> SelectedMagazines()
    {
        return MultiSelect.SortedItemContexts().Select(itemContext => itemContext.Item).OfType<Magazine>();
    }

    // The check that ItemUiContext.FindCompatibleAmmo(Magazine) runs on every round. That method itself is inlined.
    public class CompatibleAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(
                typeof(ItemUiContext.__c__DisplayClass11_0),
                nameof(ItemUiContext.__c__DisplayClass11_0._FindCompatibleAmmo_b__0));
        }

        [PatchPostfix]
        public static void Postfix(Ammo ammo, ref bool __result)
        {
            if (!__result && MultiSelect.Active)
            {
                __result = SelectedMagazines().Any(magazine => magazine.CheckCompatibility(ammo));
            }
        }
    }

    public class LoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(LoadMagContextInteractions), nameof(LoadMagContextInteractions.Load));
        }

        [PatchPrefix]
        public static bool Prefix(LoadMagContextInteractions __instance, string ammoTemplateId, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            __result = MultiSelect.LoadAmmoAll(__instance.UIContext, ammoTemplateId, false).ToIl2Cpp();
            return false;
        }
    }

    public class FilterMagPresetsPatch : ModulePatch
    {
        private static bool InPatch = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPresetContextInteractions), nameof(MagPresetContextInteractions.IsPresetCompatible));
        }

        [PatchPostfix]
        public static void Postfix(MagPresetContextInteractions __instance, MagPreset preset, ref bool __result)
        {
            if (__result || InPatch || !MultiSelect.Active)
            {
                return;
            }

            InPatch = true;
            try
            {
                __result = SelectedMagazines().Any(magazine => __instance.IsPresetCompatible(preset, magazine));
            }
            finally
            {
                InPatch = false;
            }
        }
    }

    public class LoadPresetPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPresetContextInteractions), nameof(MagPresetContextInteractions.PresetSelectHandler));
        }

        [PatchPrefix]
        public static bool Prefix(MagPresetContextInteractions __instance, MagPreset preset)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            // The game opens the preset window instead
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                return true;
            }

            __instance._uiContext.ApplyMagPreset(preset, SelectedMagazines().ToIl2CppList()).HandleExceptions();
            return false;
        }
    }
}
