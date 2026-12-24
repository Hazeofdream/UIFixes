using System;
using System.Reflection;
using AnimationEventSystem;
using EFT;
using EFT.ItemInHandSubsystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class CompassGogglesPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(Player), nameof(Player.ToggleGoggles));
    }

    [PatchPrefix]
    public static bool Prefix(Player __instance)
    {
        if (__instance._leftHandController.IsUsing)
        {
            __instance.RemoveLeftHandItem();

            Player.ItemHandsController itemHandsController = __instance.HandsController as Player.ItemHandsController;
            if (itemHandsController != null)
            {
                itemHandsController.SetCompassState(false);
            }

            if (__instance._leftHandController is LeftHandController leftHandController)
            {
                Player player = __instance;
                ILeftHandInteractionEvents events = leftHandController._events;

                Action<IAnimatorEventParameter> continuation = null;
                continuation = _ =>
                {
                    if (player == null)
                    {
                        return;
                    }

                    events.OnActionEndedEvent -= continuation;
                    player.ToggleGoggles();

                    // Don't keep the raid alive, the game never lets go of a delegate it was given
                    player = null;
                    events = null;
                };

                events.OnActionEndedEvent += continuation;
            }

            return false;
        }

        return true;
    }
}
