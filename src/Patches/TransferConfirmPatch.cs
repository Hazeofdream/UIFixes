using System.Reflection;
using System.Threading.Tasks;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class TransferConfirmPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        // TransferItemsScreen.TryCloseScreen, which asks for confirmation, is compiled into this method
        return AccessTools.DeclaredMethod(
            typeof(TransferItemsScreen.TransferItemsScreenController),
            nameof(TransferItemsScreen.TransferItemsScreenController.CloseScreenInterruption));
    }

    [PatchPrefix]
    public static bool Prefix(
        TransferItemsScreen.TransferItemsScreenController __instance,
        bool moveForward,
        ref Il2CppSystem.Threading.Tasks.Task<bool> __result)
    {
        if (Settings.ShowTransferConfirmations.Value == TransferConfirmationOption.Always || __instance.Screen == null)
        {
            return true;
        }

        __result = CloseScreen(__instance, moveForward).ToIl2Cpp();
        return false;
    }

    private static async Task<bool> CloseScreen(TransferItemsScreen.TransferItemsScreenController controller, bool moveForward)
    {
        // This cleans up any open windows that need to close
        if (!await controller.Screen._stashPanel.TryClose().AsManaged())
        {
            return false;
        }

        return await controller.__n__0(moveForward).AsManaged(); // base.CloseScreenInterruption
    }
}
