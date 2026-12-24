using System;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InputSystem;
using EFT.Settings;
using EFT.Settings.Game;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AimToggleHoldPatches
{
    public static void Enable()
    {
        new UpdateInputPatch().Enable();

        new ForceTacticalModePatch().Enable();
        new ToggleInteractionPatch().Enable();

        Settings.ToggleOrHoldAim.SettingChanged += OnSettingChanged;
        Settings.ToggleOrHoldInteract.SettingChanged += OnSettingChanged;
        Settings.ToggleOrHoldSprint.SettingChanged += OnSettingChanged;
        Settings.ToggleOrHoldTactical.SettingChanged += OnSettingChanged;
        Settings.ToggleOrHoldHeadlight.SettingChanged += OnSettingChanged;
        Settings.ToggleOrHoldGoggles.SettingChanged += OnSettingChanged;
    }

    public class UpdateInputPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InputKeyCombination), nameof(InputKeyCombination.UpdateInput));
        }

        [PatchPrefix]
        public static void Prefix(InputKeyCombination __instance, ref Il2CppSystem.Collections.Generic.List<IGameKey> inputKeys)
        {
            // BSG implemented tactical as an entirely new abomination, so I have to disable the "release tactical" 
            if (__instance.GameKey == EGameKey.ReleaseTactical && ToggleHold.IsEnabled(EGameKey.Tactical))
            {
                // The game treats null like an empty list: the key does nothing
                inputKeys = null;

                // Force BSG's tactical mode to "press"
                SetTacticalInputMode(GameSettingsGroup.ETacticalInputMode.Press);
            }
        }

        [PatchPostfix]
        public static void Postfix(InputKeyCombination __instance)
        {
            if (ToggleHold.IsEnabled(__instance.GameKey))
            {
                AddStates(__instance);
                __instance.ChangeState((InputKeyCombination.EKeyState)ToggleHoldState.Idle);
            }
        }

        // Every key combination comes through UpdateInput before it can be used, and again whenever a setting or a quickbind changes
        private static void AddStates(InputKeyCombination keyCombination)
        {
            if (keyCombination.States.Length > (int)ToggleHoldState.Idle)
            {
                return;
            }

            InputKeyCombination.KeyCombinationState[] states =
            [
                .. keyCombination.States,
                new ToggleHoldIdleState(keyCombination),
                new ToggleHoldClickOrHoldState(keyCombination),
                new ToggleHoldHoldState(keyCombination)
            ];

            keyCombination.States = states;
        }
    }

    // If using toggle/hold tactical, need to force the "tactical device mode" to be press.
    public class ForceTacticalModePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(FirearmHandsInputTranslator), nameof(FirearmHandsInputTranslator.TranslateCommand));
        }

        [PatchPrefix]
        public static void Prefix(ECommand command)
        {
            // This command flips the mode, so start from hold to have it end up at press
            if (command == ECommand.ToggleTacticalInteraction && ToggleHold.IsEnabled(EGameKey.Tactical))
            {
                SetTacticalInputMode(GameSettingsGroup.ETacticalInputMode.Hold);
            }
        }
    }

    // Begin/End Interacting is implemented as a two-state keybind, but unlike the others it's not toggle/end, it's begin/end. 
    // And none of the interactions handle receiving begin while they're active
    public class ToggleInteractionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActionPanel), nameof(ActionPanel.TranslateCommand));
        }

        [PatchPrefix]
        public static void Prefix(ActionPanel __instance, ref ECommand command)
        {
            if (command == ECommand.BeginInteracting && __instance._owner != null && __instance._owner.Player.CurrentManagedState is PlantPlayerState)
            {
                command = ECommand.EndInteracting;
            }
        }
    }

    private static void SetTacticalInputMode(GameSettingsGroup.ETacticalInputMode mode)
    {
        Singleton<SettingsManager>.Instance.Game.Settings.TacticalInputMode.SetValue(mode);
    }

    private static void OnSettingChanged(object sender, EventArgs args)
    {
        // Force BSG's tactical mode to "press"
        SetTacticalInputMode(GameSettingsGroup.ETacticalInputMode.Press);

        // Will "save" control settings, running InputKeyCombination.UpdateInput, which will set (or unset) toggle/hold behavior
        Singleton<SettingsManager>.Instance.Control.Controller.UpdateBindings();
    }
}
