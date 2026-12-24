using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class StackFirItemsPatches
{
    public static void Enable()
    {
        new ContainerStackPatch().Enable();
        new TopUpStackPatch().Enable();
    }

    public class ContainerStackPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.TryFindMergeableItem));
        }

        [PatchPrefix]
        public static bool Prefix(
            Il2CppSystem.Collections.Generic.IEnumerable<IContainer> containersToPut,
            Item itemToMerge,
            ref StackableItem mergeableItem,
            int overrideCount,
            ref bool __result)
        {
            __result = Sorter.FindStackForMerge(containersToPut, itemToMerge, out Item item, overrideCount);

            // The game only stacks StackableItems, but the methods this gets passed to work with any item that has a stack size
            mergeableItem = item == null ? null : item as StackableItem ?? new StackableItem(item.Pointer);
            return false;
        }
    }

    public class TopUpStackPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Item), nameof(Item.IsSameItem));
        }

        [PatchPrefix]
        public static bool Prefix(Item __instance, Item other, ref bool __result)
        {
            bool ignoreSpawnedInSession = Settings.MergeFIROther.Value;

            __result = __instance.TemplateId == other.TemplateId && __instance.Id != other.Id && (ignoreSpawnedInSession || __instance.SpawnedInSession == other.SpawnedInSession);
            return false;
        }
    }
}