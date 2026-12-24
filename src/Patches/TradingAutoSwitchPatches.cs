using System;
using System.Linq;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using static EFT.UI.TraderScreensGroup;

namespace UIFixes;

// Switching between buy and sell when an item is clicked is part of the game since 5.0
public static class TradingAutoSwitchPatches
{
    public static void Enable()
    {
        new RefreshOnSwitchPatch().Enable();

        new RestoreTraderPatch().Enable();
        new RememberTraderAndTabPatch().Enable();
    }

    // On switching back and forth, the for sale items aren't grayed out anymore. I can't figure out how they get set/unset
    public class RefreshOnSwitchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // TraderDealScreen.TraderModeChanged() is inlined in here
            return AccessTools.DeclaredMethod(typeof(TraderDealScreen.TraderModeTabController), nameof(TraderDealScreen.TraderModeTabController.Show));
        }

        [PatchPostfix]
        public static void Postfix(TraderDealScreen.TraderModeTabController __instance)
        {
            // Normally this is invoked on selected item change, etc.
            __instance._screen._trader.CurrentAssortment?.PreparedItemsChanged.Invoke();
        }
    }

    public class RestoreTraderPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TraderScreensGroup), nameof(TraderScreensGroup.Show));
        }

        [PatchPrefix]
        public static void Prefix(TraderScreensGroup __instance, TraderScreenController controller)
        {
            var data = __instance.GetComponent<LastTraderTabData>();
            if (data == null)
            {
                return;
            }

            // If the setting is off destroy the data
            if (!Settings.RememberLastTrader.Value)
            {
                UnityEngine.Object.DestroyImmediate(data);
                return;
            }

            // controller.Trader is null when first opening the trader screen, it's already set when returning to it as a previous screen
            if (controller.Trader == null && !string.IsNullOrEmpty(data.LastTraderId))
            {
                controller.Trader = controller.TradersList.FirstOrDefault(t => t.Id == data.LastTraderId && t.Info.Unlocked && !t.Info.Disabled);
            }

            // Leave it alone if the game asked for a specific tab
            if (controller.InitialMode == ETraderMode.Trade)
            {
                controller.InitialMode = data.LastTraderMode;
            }
        }
    }

    public class RememberTraderAndTabPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TraderScreensGroup), nameof(TraderScreensGroup.Close));
        }

        [PatchPrefix]
        public static void Prefix(TraderScreensGroup __instance)
        {
            if (!Settings.RememberLastTrader.Value || __instance.Trader == null)
            {
                return;
            }

            // The controller gets reused when returning to this screen
            __instance._traderScreenController.InitialMode = __instance._traderMode;

            var data = __instance.GetOrAddComponent<LastTraderTabData>();
            data.LastTraderId = __instance.Trader.Id;
            data.LastTraderMode = __instance._traderMode;
        }
    }

    public class LastTraderTabData(IntPtr pointer) : MonoBehaviour(pointer)
    {
        public string LastTraderId { get; set; }
        public ETraderMode LastTraderMode { get; set; }
    }
}
