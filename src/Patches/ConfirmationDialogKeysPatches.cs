using System;
using System.Reflection;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class ConfirmDialogKeysPatches
{
    public static void Enable()
    {
        new DialogWindowPatch(typeof(DialogWindow<DialogWindowContext>)).Enable();
        new DialogWindowPatch(typeof(AcceptQuestChangeWindow)).Enable();
        new DialogWindowPatch(typeof(PaginationWindow)).Enable();
        new ItemUiContextWindowPatch().Enable();
        new ErrorScreenPatch().Enable();
        new AddOfferPatch().Enable();

        new ClickOutPatch().Enable();
        new ClickOutSplitDialogPatch().Enable();
        new ClickOutItemsListPatch().Enable();
        new ClickOutErrorScreenPatch().Enable();
    }

    private static bool AcceptKeyDown()
    {
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
    }

    // Close dialogs with enter/space
    // Windows with an Update() of their own have the one from DialogWindow compiled into it, so they are patched separately
    public class DialogWindowPatch(Type type) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(type, "Update");
        }

        [PatchPostfix]
        public static void Postfix(DialogWindow<DialogWindowContext> __instance)
        {
            // Special case for StashSearchWindow
            if (!AcceptKeyDown() || __instance is StashSearchWindow)
            {
                return;
            }

            // Same conditions as for the game's Y and N keys
            if (__instance._availableToAccept && UIEventSystem.Instance.CanProcessWindowInput(__instance))
            {
                __instance.Accept();
            }
        }
    }

    // Close dialogs with enter/space
    public class ItemUiContextWindowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.Update));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (AcceptKeyDown())
            {
                if (__instance._splitDialog != null && __instance._splitDialog.gameObject.activeSelf)
                {
                    __instance._splitDialog.Accept();
                    return;
                }

                if (__instance.ItemsListWindow.isActiveAndEnabled)
                {
                    __instance.ItemsListWindow.Close();
                    return;
                }
            }
        }
    }

    // Close dialogs with enter/space
    public class ErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ErrorScreen), nameof(ErrorScreen.Awake));
        }

        [PatchPostfix]
        public static void Postfix(ErrorScreen __instance)
        {
            __instance.GetOrAddComponent<ErrorScreenKeys>();
        }
    }

    // The error screen has no Update() to patch
    public class ErrorScreenKeys(IntPtr pointer) : MonoBehaviour(pointer)
    {
        public void Update()
        {
            if (AcceptKeyDown())
            {
                GetComponent<ErrorScreen>().CloseSilent();
            }
        }
    }

    // Complete add offer dialog with enter/space
    public class AddOfferPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.Update));
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance)
        {
            if (!AcceptKeyDown() || !__instance._addOfferButton.isActiveAndEnabled || !__instance._addOfferButton.Interactable)
            {
                return;
            }

            // Not if there's a dialog on top
            if (UIEventSystem.Instance.CanProcessWindowInput(__instance))
            {
                __instance.AddOffer();
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // MessageWindow.Show() itself is never called, only this
            return AccessTools.DeclaredMethod(typeof(BaseMessageWindow), nameof(BaseMessageWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(BaseMessageWindow __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value || __instance is not MessageWindow)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent.
            // Also for some reason some MessageWindows have a Window child and some don't.
            Transform firewall = __instance.transform.Find("Firewall ") ?? __instance.transform.Find("Window/Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                __instance.UI.OnClick(button, __instance.Close);
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutSplitDialogPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // Using UpdateAcceptSubscription because there's 2 Show(), and they have 10+ args and f that
            return AccessTools.Method(typeof(SplitDialog), nameof(SplitDialog.UpdateAcceptSubscription));
        }

        [PatchPostfix]
        public static void Postfix(SplitDialog __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            Button button = __instance.transform.Find("Background")?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                button.onClick.RemoveAllListeners(); // There's no disposable here so keeping the listener count down
                button.onClick.AddListener(new Action(__instance._Awake_b__11_0)); // same as _closeButton.onClick
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutItemsListPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemsListWindow), nameof(ItemsListWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(ItemsListWindow __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent
            Transform firewall = __instance.transform.Find("Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                __instance.UI.OnClick(button, __instance.Close);
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ErrorScreen), nameof(ErrorScreen.Show));
        }

        [PatchPostfix]
        public static void Postfix(ErrorScreen __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent
            Transform firewall = __instance.transform.Find("Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                __instance.UI.OnClick(button, __instance.CloseSilent);
            }
        }
    }
}
