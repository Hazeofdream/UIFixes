using System;
using System.Reflection;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UIFixes;

public static class DropdownPatches
{
    public static ModdingScreenSlotView OpenSlotView = null;

    public static void Enable()
    {
        new ModdingScreenListenOpenPatch().Enable();
        new ModdingScreenListenClosePatch().Enable();

        new SlotViewClickOpenPatch().Enable();
        new ItemSelectionCellClickOpenPatch(typeof(ItemSelectionCell)).Enable();
        new ItemSelectionCellClickOpenPatch(typeof(FuelSelectionCell)).Enable();

        new EmptySlotRemovePointerDownPatch().Enable();
        new EmptySlotInteractablePatch().Enable();
        new EmptySlotClickPatch().Enable();

        new BackgroundClickClosePatch().Enable();

        new FixBlockedItemSwapPatch().Enable();
    }

    public class ModdingScreenListenOpenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.MenuOpenHandler));
        }

        [PatchPostfix]
        public static void Postfix(ModdingScreenSlotView __instance, ModdingScreenSlotView slotView)
        {
            if (__instance == slotView)
            {
                OpenSlotView = __instance;
            }
        }
    }

    public class ModdingScreenListenClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.MenuClosedHandler));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            OpenSlotView = null;
        }
    }

    public class BackgroundClickClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(CameraViewporter), nameof(CameraViewporter.OnEnable));
        }

        [PatchPostfix]
        public static void Postfix(CameraViewporter __instance)
        {
            __instance.GetOrAddComponent<ClickHandler>().Init(() =>
            {
                if (OpenSlotView != null)
                {
                    Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonOver);
                    OpenSlotView.DropDownButtonClickHandler();
                }
            });
        }
    }

    public class SlotViewClickOpenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ModdingSelectableItemView), nameof(ModdingSelectableItemView.OnClick));
        }

        [PatchPostfix]
        public static void Postfix(ModdingSelectableItemView __instance, PointerEventData.InputButton button, bool doubleClick)
        {
            if (button == PointerEventData.InputButton.Left && !doubleClick)
            {
                var parentView = __instance.GetComponentInParent<ModdingScreenSlotView>();
                if (parentView == null)
                {
                    return;
                }

                Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonOver);
                parentView.DropDownButtonClickHandler();
            }
        }
    }

    public class ItemSelectionCellClickOpenPatch(Type type) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(type, nameof(ItemSelectionCell.Awake));
        }

        [PatchPostfix]
        public static void Postfix(ItemSelectionCell __instance)
        {
            __instance.GetOrAddComponent<ClickHandler>().Init(() =>
            {
                Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonOver);
                __instance.DropdownButtonClickHandler();
            });
        }
    }

    // BSG uses PointerDown() here but every other choice is on click
    public class EmptySlotRemovePointerDownPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // Fully qualified because declared with the interface in the name
            return Il2CppMethods.ByNativeName(typeof(EmptyItemView), "UnityEngine.EventSystems.IPointerDownHandler.OnPointerDown");
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            return false;
        }
    }

    // This makes its empty slot not interactable, which also blocks clicks
    public class EmptySlotInteractablePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show));
        }

        [PatchPostfix]
        public static void Postfix(ModdingScreenSlotView __instance)
        {
            foreach (EmptyItemView emptyItemView in __instance._moddingItemContainer.GetComponentsInChildren<EmptyItemView>())
            {
                emptyItemView._highlight.interactable = true;
                emptyItemView._highlight.blocksRaycasts = true;
            }
        }
    }

    public class EmptySlotClickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EmptyItemView), nameof(EmptyItemView.Show));
        }

        [PatchPostfix]
        public static void Postfix(EmptyItemView __instance)
        {
            // initialize _interactable since BSG can't be bothered to
            __instance._interactable = true;

            __instance.GetOrAddComponent<ClickHandler>().Init(() =>
            {
                if (__instance.Interactable) // normal behavior
                {
                    __instance._itemContext?.ToggleSelection();
                }
                else // Patched behavior
                {
                    var parentView = __instance.GetComponentInParent<ModdingScreenSlotView>();
                    if (parentView == null)
                    {
                        return;
                    }

                    Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonOver);
                    parentView.DropDownButtonClickHandler();
                }
            });
        }
    }

    // BSG forgets to put the old item back if the new one can't be added
    public class FixBlockedItemSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EditBuildManipulation), nameof(EditBuildManipulation.Select));
        }

        [PatchPrefix]
        public static void Prefix(Slot slot, out Item __state)
        {
            __state = slot.ContainedItem;
        }

        [PatchPostfix]
        public static void Postfix(EditBuildManipulation __instance, Slot slot, bool __result, Item __state)
        {
            if (!__result && __state != null && slot.ContainedItem == null)
            {
                ItemManipulator.AddWithoutRestrictions(__state, slot.CreateItemAddress(), __instance.InventoryController);
            }
        }
    }

    public class ClickHandler(IntPtr pointer) : MonoBehaviour(pointer), IPointerClickHandler
    {
        private Action _onClick;

        public void Init(Action onClick)
        {
            _onClick = onClick;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                _onClick();
            }
        }

        public void OnDestroy() => this.LetGo();
    }
}
