using System;
using System.Linq;
using System.Reflection;
using ChatShared;
using EFT;
using EFT.UI;
using EFT.UI.Chat;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class MailPatches
{
    public static void Enable()
    {
        // Send read requests to the server
        new ActuallyReadMessagesPatch().Enable();
        new ReadMessagesTimerPatch().Enable();

        // Show the new message icons for messages with attachments
        new AttachmentsAreNewPatch().Enable();
        new MenuAttachmentsAreNewPatch().Enable();
        new DialogueViewAttachmentsAreNewPatch().Enable();

        // Handle transfer items screen
        new UpdateCountsAfterTransferPatch().Enable();

        // Block the places that clear AttachmentsNew
        new DialogueViewSelectedPatch().Enable(); // Upon selecting a dialog
        new KeepAttachmentsCountPatch().Enable(); // Also upon selecting a dialog
        new MenuTaskBarPatch().Enable(); // Also upon selecting a dialog
        new SocialNetworkDisplayPatch().Enable(); // Upon receiving a message via socket

        // Best effort to handle expired attachments
        new InvokeAttachmentsChangedPatch().Enable();
        new HandleExpiredMessagesPatch().Enable();
    }

    public class ActuallyReadMessagesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.SetDialogueSelected));
        }

        // Must be prefix because it fires events whose handlers will set Dialog.New to 0
        [PatchPrefix]
        public static void Prefix(SocialNetwork __instance, UpdatableChatDialogue dialogue, bool isSelected)
        {
            if (isSelected && dialogue != null)
            {
                __instance.AddDialogueToReadQueue(dialogue); // Adds it to list of dialogs to be marked read when the timer goes
            }
        }
    }

    public class ReadMessagesTimerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ChatScreen), nameof(ChatScreen.Update));
        }

        [PatchPrefix]
        public static void Prefix(ChatScreen __instance)
        {
            // Update is hardcoded to 80 seconds. Rather than try to change that, just lie to it about when it last sent
            DateTime nextRead = __instance._lastResponse.ToManaged().AddSeconds(Settings.MailReadQueueTime.Value);
            if (DateTimeExtensions.UtcNow.ToManaged() > nextRead)
            {
                __instance._lastResponse = new Il2CppSystem.DateTime(0);
            }
        }
    }

    public class AttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.DisplayMessage), [typeof(DialogueChatMessage), typeof(UpdatableChatDialogue)]);
        }

        [PatchPrefix]
        public static void Prefix(DialogueChatMessage message, UpdatableChatDialogue dialogue)
        {
            // Normally it won't increment new if it has rewards
            if (message.HasRewards)
            {
                dialogue.New++;
            }
        }
    }

    public class MenuAttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MenuTaskBar), nameof(MenuTaskBar.LastMessageUpdatedHandler));
        }

        [PatchPostfix]
        public static void Postfix(MenuTaskBar __instance, Il2CppSystem.Collections.Generic.KeyValuePair<UpdatableChatDialogue, DialogueChatMessage> pair)
        {
            if (!__instance._social.CanReadDialogue(pair.Key))
            {
                return;
            }

            // Normally it won't increment new if it has rewards
            if (pair.Value.HasRewards)
            {
                __instance.NewMessagesCount++;
            }
        }
    }

    public class DialogueViewAttachmentsAreNewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.UpdateLastMessage));
        }

        [PatchPrefix]
        public static void Prefix(DialogueView __instance, DialogueChatMessage message)
        {
            if (__instance._selected)
            {
                return;
            }

            // Normally it won't increment new if it has rewards
            if (message.HasRewards)
            {
                __instance.NewMessagesCount = __instance._dialogue.New;
            }
        }
    }

    public class UpdateCountsAfterTransferPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TransferItemsScreen), nameof(TransferItemsScreen.Close));
        }

        [PatchPostfix]
        public static async void Postfix(TransferItemsScreen __instance)
        {
            var messages = __instance._messages?.ToArray();
            if (messages == null || messages.Length == 0)
            {
                return;
            }

            var dialogue = GetDialogFromMessage(messages[0], __instance._itemUiContext.Session.SocialNetwork);
            if (dialogue == null)
            {
                return;
            }

            // Need to flush any moves
            await __instance._itemUiContext.ClientSession.FlushOperationQueue().AsManaged();

            // count messages that no longer have rewards
            var claimed = messages.Count(m => !m.DisplayRewardStatus);

            // Update dialog
            dialogue.AttachmentsNew -= claimed;
            if (dialogue.AttachmentsNew <= 0)
            {
                dialogue.HasMessagesWithRewards = false;
            }

            dialogue.OnDialogueAttachmentsChanged.Invoke();

            // If the chat screen is already open, I have to use UI to reach into it to update the attachment count
            var dialogueViews = MonoBehaviourSingleton<CommonUI>.Instance.ChatScreen.GetComponentsInChildren<DialogueView>();
            var dialogueView = dialogueViews.FirstOrDefault(dv => dv._dialogue == dialogue);
            if (dialogueView != null)
            {
                dialogueView.NewAttachmentsMessagesCount = dialogue.AttachmentsNew;
            }

            // update menu
            MonoBehaviourSingleton<PreloaderUI>.Instance.MenuTaskBar.SetNewMessagesCount();
        }

        private static UpdatableChatDialogue GetDialogFromMessage(DialogueChatMessage message, SocialNetwork socialNetwork)
        {
            string dialogueId;
            if (message.Member != null)
            {
                dialogueId = message.Member.Id;
            }
            else if (message.Type == EMessageType.SystemMessage)
            {
                dialogueId = socialNetwork.SystemMember.Id;
            }
            else
            {
                Plugin.Instance.Logger.LogError("UIFixes: Can't find dialogue ID from message");
                return null;
            }

            return socialNetwork.Dialogues.FirstOrDefault(d => d._id == dialogueId);
        }
    }

    // Block places that try to clear AttachmentsNew
    public class MenuTaskBarPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // Runs: InitSocial subscribes this method itself to the event
#pragma warning disable SPT0001
            return AccessTools.Method(typeof(MenuTaskBar), nameof(MenuTaskBar.DialogueSelectedHandler));
#pragma warning restore SPT0001
        }

        [PatchPrefix]
        public static bool Prefix(MenuTaskBar __instance, UpdatableChatDialogue dialogue)
        {
            if (dialogue != null)
            {
                dialogue.New = 0;
            }

            __instance.SetNewMessagesCount();
            return false;
        }
    }

    // SelectView sets NewAttachmentsMessagesCount to 0, KeepAttachmentsCountPatch ignores that
    public class DialogueViewSelectedPatch : ModulePatch
    {
        public static bool Selecting { get; private set; }

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.SelectView));
        }

        [PatchPrefix]
        public static void Prefix(bool value)
        {
            Selecting = value;
        }

        [PatchFinalizer]
        public static void Finalizer()
        {
            Selecting = false;
        }
    }

    public class KeepAttachmentsCountPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.PropertySetter(typeof(DialogueView), nameof(DialogueView.NewAttachmentsMessagesCount));
        }

        [PatchPrefix]
        public static bool Prefix(int value)
        {
            return value != 0 || !DialogueViewSelectedPatch.Selecting;
        }
    }

    public class SocialNetworkDisplayPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.DisplayMessage), [typeof(DialogueChatMessage), typeof(UpdatableChatDialogue)]);
        }

        [PatchPrefix]
        public static void Prefix(UpdatableChatDialogue dialogue, out int __state)
        {
            __state = dialogue.AttachmentsNew;
        }

        [PatchPostfix]
        public static void Postfix(DialogueChatMessage message, UpdatableChatDialogue dialogue, int __state)
        {
            // It's set to 0 if the dialogue is open
            if (dialogue.AttachmentsNew < __state)
            {
                dialogue.AttachmentsNew = __state;
            }

            if (message.HasRewards)
            {
                dialogue.HasMessagesWithRewards = true;
            }
        }
    }

    // Normally this event is invoked when HasMessagesWithRewards changes - but it should be invoked on first load, because 
    // even if the value is the same, it's going from unloaded default value (false) to real value
    public class InvokeAttachmentsChangedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // The callback in UpdateDialogMessages
            return AccessTools.Method(typeof(UpdatableChatDialogue), nameof(UpdatableChatDialogue._UpdateDialogMessages_b__43_0));
        }

        [PatchPrefix]
        public static void Prefix(UpdatableChatDialogue __instance, out bool __state)
        {
            __state = __instance.MessagesLoaded;
        }

        [PatchPostfix]
        public static void Postfix(UpdatableChatDialogue __instance, bool __state)
        {
            if (!__state && __instance.MessagesLoaded) // if this is first load and it was successful
            {
                __instance.OnDialogueAttachmentsChanged.Invoke();
            }
        }
    }

    public class HandleExpiredMessagesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogueView), nameof(DialogueView.Show));
        }

        // AttachmentsNew is only sent in intial load all dialogs request, and may included expired messages
        // HasMessagesWithRewards is sent when fetching specific dialog and is accurate due to server cleanup
        // Problem here is I only decrement AttachmentsNew when you transfer items
        // When you load a dialog it doesn't update AttachmentsNew, and with pagination I can't tell if there are more messages that have attachments
        // Can handle the 0 attachments case because HasMessagesWithRewards will be false, so in that case can set AttachmentsNew to 0
        // Leaves problematic case of HasMessagesWithRewards = true, but some have expired since the server cleaned up, so count will be off
        [PatchPostfix]
        public static void Postfix(DialogueView __instance)
        {
            DialogueView view = __instance;
            view.UI.AddDisposable(view._dialogue.OnDialogueAttachmentsChanged.Bind(new Action(() =>
            {
                if (view?._dialogue is { MessagesLoaded: true, HasMessagesWithRewards: false, AttachmentsNew: > 0 })
                {
                    view._dialogue.AttachmentsNew = 0;
                    view.NewAttachmentsMessagesCount = 0;
                    MonoBehaviourSingleton<PreloaderUI>.Instance.MenuTaskBar.SetNewMessagesCount();
                }
            })));

            // The game keeps the handler above forever, so it shouldn't hold on to the view
            view.UI.OnDispose(() => view = null);
        }
    }
}
