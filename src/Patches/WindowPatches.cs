using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class WindowPatches
{
    public static void Enable()
    {
        new WindowOpenPatch(nameof(ItemUiContext.Inspect)).Enable();
        new WindowOpenPatch(nameof(ItemUiContext.OpenItem)).Enable(); // grids
        new CloseAllWindowsPatch().Enable();

        new InventoryShowPatch().Enable();
        new InventoryTabShownPatch().Enable();
        new InventoryClosePatch().Enable();

        new KeepWindowOnScreenPatch(nameof(ItemUiContext.Inspect)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.EditTag)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenInsuranceWindow)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenRepairWindow)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenItem)).Enable(); // grids

        new KeepTopOnScreenPatch().Enable();

        new BorderPrioritizedWindow().Enable();
    }

    public class WindowOpenPatch(string methodName) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), methodName);
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (__instance._windows.LastOrDefault() is ItemUiContext.WindowData windowData)
            {
                WindowManager.Instance.OnOpen(windowData);
            }
        }
    }

    // Screens close all windows when they change. Only windows that were closed on their own shouldn't be restored
    public class CloseAllWindowsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.CloseAllWindows));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            WindowManager.ClosingAllWindows = true;
        }

        [PatchFinalizer]
        public static void Finalizer()
        {
            WindowManager.ClosingAllWindows = false;
        }
    }

    // Whether the inventory is opening, and the windows have to be restored once it has
    private static bool RestorePending = false;

    public class InventoryShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.FirstMethod(typeof(InventoryScreen), m => m.Name == nameof(InventoryScreen.Show) && m.GetParameters().Length > 1);
        }

        [PatchPrefix]
        public static void Prefix()
        {
            // Only restore windows out of raid
            RestorePending = !Plugin.InRaid();
            if (!RestorePending)
            {
                WindowManager.Instance.Clear();
            }
        }
    }

    // Showing the inventory takes a few frames, and switching to its first tab is the last thing it does
    public class InventoryTabShownPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InventoryScreen), nameof(InventoryScreen.TrySwitchTab));
        }

        [PatchPostfix]
        public static async void Postfix(InventoryScreen __instance, Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (!RestorePending)
            {
                return;
            }

            RestorePending = false;

            // WhenAny, because it doesn't throw if the task failed
            await Task.WhenAny(__result.AsManaged());
            await Task.Yield();

            if (__instance != null && __instance.isActiveAndEnabled)
            {
                WindowManager.Instance.RestoreWindows(__instance._itemContext);
            }
        }
    }

    public class InventoryClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InventoryScreen), nameof(InventoryScreen.Close));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            WindowManager.Instance.SaveWindows();
        }
    }

    public class KeepWindowOnScreenPatch(string methodName) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), methodName);
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (__instance._children.LastOrDefault() is UIInputNode newWindow)
            {
                newWindow.CorrectPosition();
            }
        }
    }

    // Duplicates the function but specifically checks top only.
    // The existing code checks bottom before top, which prefers to keep bottom on screen
    // We want the top on the screen
    public class KeepTopOnScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(RectTransformExtensions),
                nameof(RectTransformExtensions.CorrectPositionResolution),
                [typeof(RectTransform), typeof(RectTransform), typeof(MarginsRect)]);
        }

        [PatchPostfix]
        public static void Postfix(RectTransform transform, RectTransform referenceTransform, MarginsRect margins)
        {
            MarginsRect distanceToBorders = transform.GetDistanceToBorders(referenceTransform, margins);
            if (distanceToBorders.Top.Negative())
            {
                Vector2 vector = transform.position;
                vector.y += distanceToBorders.Top;
                Vector2 vector2 = transform.GetTopLeftToPivotDelta() * transform.lossyScale;
                Vector2 vector3 = vector + vector2;
                Vector2 vector4 = new((float)Math.Round(vector3.x), (float)Math.Round(vector3.y));
                transform.position = vector4 - vector2;
            }
        }
    }

    public class BorderPrioritizedWindow : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridWindow), nameof(GridWindow.SetSelectedAsTargetVisual));
        }

        [PatchPostfix]
        public static void Postfix(GridWindow __instance, bool selected)
        {
            if (!Settings.HighlightPrioritizedWindowBorder.Value)
            {
                return;
            }

            // border is not normally changed so I couldn't find a cached property
            var border = __instance.transform.Find("Border")?.GetComponent<Image>();
            if (border == null)
            {
                return;
            }

            border.color = selected ? __instance._iconColorSelected : __instance._iconColorIdle;
        }
    }
}
