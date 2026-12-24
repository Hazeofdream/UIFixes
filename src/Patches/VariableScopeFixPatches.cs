using System.Linq;
using System.Reflection;
using EFT;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

// The following fixes are copied from Fika, and are only run if Fika isn't present (since Fika does these already)
public static class VariableScopeFixPatches
{
    public static void Enable()
    {
        if (!Plugin.FikaPresent() && Settings.VariableScopeFix.Value)
        {
            new FirearmsUpdateModsPatch().Enable();
            new FirearmsValidateScopeSmoothZoomPatch().Enable();
        }
    }

    public class FirearmsUpdateModsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Firearms), nameof(Firearms.UpdateModsVisualControllers));
        }

        [PatchPrefix]
        public static bool Prefix(Firearms __instance)
        {
            if (__instance.Player != null && !__instance.Player.IsYourPlayer)
            {
                __instance._tacticalComboVisualControllers = GetComponents<TacticalComboVisualController>(__instance);
                __instance._sightModVisualControllers = GetComponents<SightModVisualControllers>(__instance);
                __instance._launcherViauslControllers = GetComponents<LauncherViauslController>(__instance);
                __instance._bipodViewController = GetComponents<BipodViewController>(__instance).FirstOrDefault();

                return false;
            }

            return true;
        }

        private static T[] GetComponents<T>(Firearms firearms) where T : Component
        {
            return firearms._weaponHierarchy.GetComponentsInChildrenActiveIgnoreFirstLevel<T>().ToArray();
        }
    }

    public class FirearmsValidateScopeSmoothZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Firearms), nameof(Firearms.ValidateScopeSmoothZoomUpdate));
        }

        [PatchPrefix]
        public static bool Prefix(Firearms __instance)
        {
            return __instance.Player == null || __instance.Player.IsYourPlayer;
        }
    }
}
