using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InputSystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class QueueInputPatches
{
    public static void Enable()
    {
        new AimPatch().Enable();
        new ReloadPatch().Enable();

        new BreathPatch().Enable();

        new MapKeyBindingsPatch().Enable();
    }

    public class AimPatch : ModulePatch
    {
        private static bool InAttempt = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.SetAim), [typeof(bool)]);
        }

        [PatchPostfix]
        public static void Postfix(Player.FirearmController __instance, bool value)
        {
            var firearmController = __instance;
            if (firearmController == null && __instance._player != null)
            {
                // At certain times during weapon switch, the old firearm controller has been destroyed but is still hooked up, grab the new one
                firearmController = __instance._player.HandsController as Player.FirearmController;
            }

            if (!Settings.QueueHeldInputs.Value || InAttempt || firearmController == null)
            {
                return;
            }

            InputRepeater repeater;
            if (value && !firearmController.IsAiming)
            {
                repeater = __instance._player.GetOrAddComponent<InputRepeater>();
                repeater.BeginTrying(EGameKey.Aim, () =>
                {
                    if (firearmController == null)
                    {
                        firearmController = __instance._player.HandsController as Player.FirearmController;
                        if (firearmController == null)
                        {
                            return true;
                        }
                    }

                    InAttempt = true;
                    firearmController.SetAim(true);
                    InAttempt = false;

                    return firearmController.IsAiming;
                });
            }
            else if (!value)
            {
                repeater = __instance._player.GetComponent<InputRepeater>();
                if (repeater != null)
                {
                    repeater.StopTrying();
                }
            }
        }
    }

    public class ReloadPatch : ModulePatch
    {
        private static bool InAttempt = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(FirearmHandsInputTranslator), nameof(FirearmHandsInputTranslator.Reload));
        }

        [PatchPrefix]
        public static void Postfix(FirearmHandsInputTranslator __instance)
        {
            if (!Settings.QueueHeldInputs.Value || InAttempt)
            {
                return;
            }

            var firearmController = __instance._controller as Player.FirearmController;

            InputRepeater repeater;
            if (firearmController == null || !firearmController.CanStartReload())
            {
                var inputTranslator = __instance;
                repeater = __instance._player.GetOrAddComponent<InputRepeater>();
                repeater.BeginTrying(EGameKey.ReloadWeapon, () =>
                {
                    if (firearmController == null)
                    {
                        // No way to tell if inputTranslator is still hooked up, just refresh it for a new firearm controller
                        inputTranslator = GetInputTranslator();
                        if (inputTranslator == null)
                        {
                            return true;
                        }

                        firearmController = inputTranslator._controller as Player.FirearmController;
                        if (firearmController == null)
                        {
                            // For some reason the firearm controller is destroyed way before the input translator is. Just keep trying
                            return false;
                        }
                    }

                    if (!firearmController.CanStartReload())
                    {
                        return false;
                    }

                    InAttempt = true;
                    inputTranslator.Reload();
                    InAttempt = false;

                    return firearmController.CurrentHandsOperation is Player.FirearmController.ReloadExternalMagOperation;
                });
            }
            else
            {
                repeater = __instance._player.GetComponent<InputRepeater>();
                if (repeater != null)
                {
                    repeater.StopTrying();
                }
            }
        }

        private static FirearmHandsInputTranslator GetInputTranslator()
        {
            var game = Singleton<AbstractGame>.Instance;
            if (game == null)
            {
                return null;
            }

            if (game is HideoutGame hideoutGame)
            {
                return hideoutGame.PlayerOwner.HandsInputTranslator as FirearmHandsInputTranslator;
            }

            return game is LocalGame localGame ? localGame.PlayerOwner.HandsInputTranslator as FirearmHandsInputTranslator : null;
        }
    }

    // Moving while aimed down sights releases hold breath, this patch lets the player enter
    // the hold-breath state when the key is held after moving.
    public class BreathPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(IdlePlayerState), nameof(IdlePlayerState.Enter));
        }

        [PatchPostfix]
        public static void Postfix(IdlePlayerState __instance)
        {
            if (!Settings.QueueHeldInputs.Value)
            {
                return;
            }

            var player = __instance.MovementContext._player;
            if (!player.IsYourPlayer || player.HandsController is not { IsAiming: true })
            {
                return;
            }

            if (!InputHelper.IsKeyHeld(EGameKey.Breath))
            {
                return;
            }

            player.Physical.HoldBreath(true);
        }
    }

    public class MapKeyBindingsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InputPreset), nameof(InputPreset.UpdateBindings));
        }

        [PatchPostfix]
        public static void Postfix(InputPreset __instance)
        {
            InputHelper.MapKeyBindings(__instance);
        }
    }
}
