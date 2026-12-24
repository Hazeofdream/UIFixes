using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class QuestKeysPatches
{
    public static bool QuestMessageVisible = false;

    public static void Enable()
    {
        new BigButtonPatch().Enable();
        new DebounceStatusNotifyPatch().Enable();
    }

    // Hook up listener to Accept/Complete button
    public class BigButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuestView), nameof(QuestView.Awake));
        }

        [PatchPostfix]
        public static void Postfix(QuestView __instance)
        {
            var listener = __instance._button.GetOrAddComponent<ButtonListener>();
            listener.Button = __instance._button;
        }
    }

    public class DebounceStatusNotifyPatch : ModulePatch
    {
        private static readonly Dictionary<MongoID, EQuestStatus> RecentQuestStatuses = [];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestControllerClient), nameof(QuestControllerClient.TryNotifyConditionalStatusChanged));
        }

        [PatchPrefix]
        public static bool Prefix(Quest quest)
        {
            MongoID questId = quest.Template.Id;
            if (RecentQuestStatuses.TryGetValue(questId, out EQuestStatus status) && status == quest.QuestStatus)
            {
                return false;
            }

            if (ItemUiContext.Instance != null)
            {
                RecentQuestStatuses[questId] = quest.QuestStatus;
                ItemUiContext.Instance.WaitSeconds(1, Il2CppHelper.Once(() => RecentQuestStatuses.Remove(questId)));
            }

            return true;
        }
    }

    public class ButtonListener(IntPtr pointer) : MonoBehaviour(pointer)
    {
        public DefaultUIButton Button { get; set; }

        public void Update()
        {
            bool questDialogVisible = ItemUiContext.Instance._delayTypeWindow.gameObject.activeSelf;
            if (!questDialogVisible && Button.Interactable && Input.GetKeyDown(KeyCode.Return))
            {
                Button.OnClick.Invoke();
            }
        }

        public void OnDestroy() => this.LetGo();
    }
}