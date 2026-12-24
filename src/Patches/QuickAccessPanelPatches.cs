using System;
using System.Reflection;
using Comfort.Common;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Settings;
using EFT.Settings.Control;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Settings;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UIFixes;

public static class QuickAccessPanelPatches
{
    public static void Enable()
    {
        new FixWeaponBindsDisplayPatch().Enable();
        new BoundItemViewTextPatch().Enable();
        new BindPanelTextPatch().Enable();
        new RotationPatch().Enable();

        new FixVisibilityPatch().Enable();
        new TranslateCommandHackPatch().Enable();
        new LeaveHideoutPatch().Enable();
    }

    // Fix the displayed keybinds being hardcoded to "1", "2", "3"
    public class FixWeaponBindsDisplayPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // FastAccessGrenadeItemView has its own copy, but is never bound to a weapon slot
#pragma warning disable SPT0002
            return AccessTools.Method(typeof(ControlSettingsGroup), nameof(ControlSettingsGroup.GetBoundItemNames));
#pragma warning restore SPT0002
        }

        [PatchPostfix]
        public static void Postfix(ControlSettingsGroup __instance, EBoundItem boundItem, bool shortFormat, ref string __result)
        {
            switch (boundItem)
            {
                case EBoundItem.Item1:
                    __result = __instance.GetKeyName(EGameKey.SecondaryWeapon, shortFormat);
                    break;
                case EBoundItem.Item2:
                    __result = __instance.GetKeyName(EGameKey.PrimaryWeaponFirst, shortFormat);
                    break;
                case EBoundItem.Item3:
                    __result = __instance.GetKeyName(EGameKey.PrimaryWeaponSecond, shortFormat);
                    break;
            }
        }
    }

    // Shorten the keybind on the quickbar
    public class BoundItemViewTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BoundItemView), nameof(BoundItemView.Show));
        }

        [PatchPostfix]
        public static void Postfix(BoundItemView __instance)
        {
            if (__instance.HotKey == null || __instance.HotKey.text == null)
            {
                return;
            }

            var bindPanel = __instance.HotKey.transform.parent.gameObject;
            ShortenText(bindPanel, __instance.HotKey, __instance.BoundIndex);
        }
    }

    // Shorten the quickbind on the equipment item itself
    public class BindPanelTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BindPanel), nameof(BindPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(BindPanel __instance, EBoundItem slotName)
        {
            // Required because there's some kind of late adjustment that screws with the offset
            ShortenText(__instance.gameObject, __instance._hotKey, slotName);
        }
    }

    private static void ShortenText(GameObject bindPanel, TextMeshProUGUI hotkey, EBoundItem boundItem)
    {
        if (hotkey == null || hotkey.text == null)
        {
            return;
        }

        var tooltip = bindPanel.GetComponent<KeybindTooltip>();
        if (Settings.ShortenKeyBinds.Value && hotkey.text.Length > 2 && hotkey.text != "...")
        {
            hotkey.text = "...";
            hotkey.fontSize = 22f;
            hotkey.margin = new(0f, 0f, 0f, 14f);

            if (tooltip == null)
            {
                tooltip = bindPanel.AddComponent<KeybindTooltip>();
            }

            // The panel only has the abbreviated name
            tooltip.Text = Singleton<SettingsManager>.Instance.Control.Settings.GetBoundItemNames(boundItem);
        }
        else if (tooltip != null)
        {
            hotkey.fontSize = 14f;
            hotkey.margin = new(0f, 0f, 0f, 0f);
            UnityEngine.Object.Destroy(tooltip);
        }
    }

    public class KeybindTooltip(IntPtr pointer) : MonoBehaviour(pointer), IPointerEnterHandler, IPointerExitHandler
    {
        public string Text;

        public void OnPointerEnter(PointerEventData eventData)
        {
            var tooltip = ItemUiContext.Instance.Tooltip;
            if (tooltip != null)
            {
                tooltip.Show(Text);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            var tooltip = ItemUiContext.Instance.Tooltip;
            if (tooltip != null)
            {
                tooltip.Close();
            }
        }

        public void OnDestroy() => this.LetGo();
    }

    // Don't rotate items on the quickbar if they're already square
    public class RotationPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuickSlotItemView), nameof(QuickSlotItemView.UpdateScale));
        }

        [PatchPostfix]
        public static void Postfix(QuickSlotItemView __instance)
        {
            var iconScale = __instance.IconScale;
            if (!iconScale.HasValue)
            {
                return;
            }

            // Still need to be scaled though!
            IntVec2 cellSize = __instance.Item.CalculateCellSize();
            if (cellSize.X == cellSize.Y)
            {
                Transform transform = __instance.MainImage.transform;
                transform.localRotation = Quaternion.identity;

                Vector3 size = __instance.MainImage.rectTransform.rect.size;
                float xScale = iconScale.Value.x / Mathf.Abs(size.x);
                float yScale = iconScale.Value.y / Mathf.Abs(size.y);
                transform.localScale = Vector3.one * Mathf.Min(xScale, yScale);
            }
        }
    }

    public class FixVisibilityPatch : ModulePatch
    {
        public static bool Ignorable = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryScreenQuickAccessPanel), nameof(InventoryScreenQuickAccessPanel.SetVisibility));
        }

        // This method is a mess. The visibility setting has to be ignored in some cases, respected in others
        // In most calls, visible=true must be followed regardless of setting preference, e.g. mag selection
        // When coming from translatecommand, which is when you hit a quickbind key, visible=true can be ignored if the setting is never
        // Ironically this is also the only time that autohide matters, since the other places will explicitly call hide
        // visible=false can always be ignored if setting is always
        [PatchPrefix]
        public static bool Prefix(InventoryScreenQuickAccessPanel __instance, bool visible)
        {
            EVisibilityMode quickSlotsVisibility = Singleton<SettingsManager>.Instance.Game.Settings.QuickSlotsVisibility.Value;

            bool shouldShow = visible && !__instance.IsDisabled;
            bool blocked = Ignorable && quickSlotsVisibility == EVisibilityMode.Never;

            if (shouldShow && !blocked)
            {
                bool autohide = Ignorable && quickSlotsVisibility == EVisibilityMode.Autohide;
                __instance.AnimatedShow(autohide);
            }
            else if (!shouldShow && quickSlotsVisibility != EVisibilityMode.Always)
            {
                __instance.AnimatedHide();
            }

            return false;
        }
    }

    public class TranslateCommandHackPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryScreenQuickAccessPanel), nameof(InventoryScreenQuickAccessPanel.TranslateCommand));
        }

        [PatchPrefix]
        public static void Prefix(ECommand command)
        {
            FixVisibilityPatch.Ignorable = QuickUseSelectorUtil.SlotBySelectCommandDictionary.ContainsKey(command);
        }

        [PatchPostfix]
        public static void Postfix()
        {
            FixVisibilityPatch.Ignorable = false;
        }
    }

    public class LeaveHideoutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EftBattleUIScreen.HideoutBattleUIScreenController), nameof(EftBattleUIScreen.HideoutBattleUIScreenController.CloseAction));
        }

        // Upon entering the hideout (in first person), the quickbar is disabled. BSG never re-enables it!
        [PatchPrefix]
        public static void Prefix(EftBattleUIScreen.HideoutBattleUIScreenController __instance)
        {
            __instance.OnShootingRangeStatus(true);
        }
    }
}
