using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.Matchmaker;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// If a player is inspected during loading after the SinglePlayerInventoryController is constructed, the controller is 
// overwritten and bugs ensue. Block the eye from doing anything once the controller has been created
public class FixPlayerInspectPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return Il2CppMethods.ByNativeName(typeof(PartyInfoPanel), "<Show>g__HandleOnPlayerEquipmentClick|12_2");
    }

    [PatchPrefix]
    public static bool Prefix(RaidPlayer raidPlayer)
    {
        var equipment = raidPlayer.PlayerVisualRepresentation.Equipment;
        return equipment.CurrentAddress.GetOwnerOrNull() is not Player.PlayerOwnerInventoryController;
    }
}