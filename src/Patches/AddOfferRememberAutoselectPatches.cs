using System.Reflection;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AddOfferRememberAutoselectPatches
{
    public static void Enable()
    {
        new RememberAutoselectPatch().Enable();
        new RestoreAutoselectPatch().Enable();

        Settings.RememberAutoselectSimilar.Subscribe(enabled =>
        {
            if (!enabled)
            {
                Settings.LastAutoselectSimilar.Value = Settings.NothingRemembered;
            }
        });
    }

    public class RememberAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // Runs: Awake adds this method itself to the toggle as a listener
#pragma warning disable SPT0001
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.AutoSelectSimilarChanged));
#pragma warning restore SPT0001
        }

        [PatchPostfix]
        public static void Postfix(bool value)
        {
            if (Settings.RememberAutoselectSimilar.Value)
            {
                Settings.LastAutoselectSimilar.Value = value ? 1 : 0;
            }
        }
    }

    public class RestoreAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.Awake));
        }

        [PatchPrefix]
        public static void Prefix(AddOfferWindow __instance)
        {
            if (Settings.RememberAutoselectSimilar.Value && Settings.LastAutoselectSimilar.Value != Settings.NothingRemembered)
            {
                __instance._autoSelectSimilar.UpdateValue(Settings.LastAutoselectSimilar.Value == 1);
            }
        }
    }
}