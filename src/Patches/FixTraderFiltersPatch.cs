using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class FixTraderFiltersPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(HierarchyFilterTab), nameof(HierarchyFilterTab.Select));
    }

    [PatchPrefix]
    public static bool Prefix(HierarchyFilterTab __instance, bool sendCallback, bool uiOnly)
    {
        // BSG passes uiOnly on to the hierarchical parents, and it is always false.
        // The consequence of this is the parents think they are truly selected, and 
        // then when deselect is called (which doesn't have this bug) they don't get deselected.
        for (HierarchyFilterTab parent = __instance.Parent; parent != null; parent = parent.Parent)
        {
            parent.UpdateVisual(true, true);
        }

        __instance.UpdateVisual(true, uiOnly);

        if (sendCallback)
        {
            __instance.Controller?.Show();
        }

        return false;
    }
}
