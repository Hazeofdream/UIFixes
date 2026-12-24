using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class AssortUnlocksPatch : ModulePatch
{
    private static bool Loading = false;
    private static Dictionary<string, string> AssortUnlocks = null;

    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(OfferView), nameof(OfferView.AvailableOfferStatus));
    }

    [PatchPostfix]
    public static void Postfix(OfferView __instance)
    {
        if (!Settings.ShowRequiredQuest.Value)
        {
            return;
        }

        if (AssortUnlocks == null && !Loading)
        {
            Loading = true;

            _ = LoadAssortUnlocks();
        }

        if (__instance.Offer.Locked)
        {
            if (AssortUnlocks != null && AssortUnlocks.TryGetValue(__instance.Offer.Item.Id, out string questName))
            {
                __instance._hoverTooltipArea.SetMessageText(__instance._hoverTooltipArea.Message + " (" + questName.Localized() + ")", true);
            }
        }
    }

    private static async Task LoadAssortUnlocks()
    {
        try
        {
            string json = await RequestHandler.GetJsonAsync("/uifixes/assortUnlocks");
            if (!String.IsNullOrEmpty(json))
            {
                AssortUnlocks = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            }

            Loading = false;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex);
        }
    }
}
