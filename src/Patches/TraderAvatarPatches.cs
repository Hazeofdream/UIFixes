using System.Linq;
using System.Reflection;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class TraderAvatarPatches
{
    private const string DailyIconName = "AvailableOperationsQuests";

    public static void Enable()
    {
        new CreateIconPatch().Enable();
        new ShowIconPatch().Enable();
    }

    private static Transform FindDailyIcon(TraderAvatar traderAvatar)
    {
        return traderAvatar._availableToStartQuestsIcon.transform.parent.Find(DailyIconName);
    }

    public class CreateIconPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderAvatar), nameof(TraderAvatar.Show));
        }

        [PatchPrefix]
        public static void Prefix(TraderAvatar __instance)
        {
            if (!Settings.DailyQuestIcon.Value || FindDailyIcon(__instance) != null)
            {
                return;
            }

            GameObject startIcon = __instance._availableToStartQuestsIcon;
            GameObject dailyIcon = UnityEngine.Object.Instantiate(startIcon, startIcon.transform.parent, false);
            dailyIcon.name = DailyIconName;
            dailyIcon.SetActive(false);
            dailyIcon.transform.SetSiblingIndex(startIcon.transform.GetSiblingIndex() + 1);

            var image = dailyIcon.GetComponent<Image>();
            image.sprite = EFTHardSettings.Instance.StaticIcons.QuestIconTypeSprites[EQuestIconType.Daily];
            image.color = new Color(0.55f, 1f, 0.2f, 1f);
            image.rectTransform.sizeDelta = new Vector2(20f, 20f);

            var group = startIcon.transform.parent.GetComponent<VerticalLayoutGroup>();
            if (group != null)
            {
                group.childAlignment = TextAnchor.UpperCenter;
                group.spacing = -5f;
                var groupRect = group.RectTransform();
                groupRect.anchorMin = new Vector2(1f, 1f);
                groupRect.localPosition = new Vector3(groupRect.localPosition.x - 15f, groupRect.localPosition.y, groupRect.localPosition.z);
            }
        }
    }

    public class ShowIconPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderAvatar), nameof(TraderAvatar.UpdateConditionalStatus));
        }

        // Differentiate between daily and non-daily quests available for start
        [PatchPostfix]
        public static void Postfix(TraderAvatar __instance)
        {
            Transform dailyIcon = FindDailyIcon(__instance);
            if (dailyIcon == null)
            {
                return;
            }

            GameObject startIcon = __instance._availableToStartQuestsIcon;
            bool onlyDaily = Settings.DailyQuestIcon.Value && startIcon.activeSelf && __instance._questController.Quests
                .GetQuests(__instance._traderInfo.Id)
                .Where(q => q.QuestStatus == EQuestStatus.AvailableForStart)
                .All(q => q is DailyQuest);

            if (onlyDaily)
            {
                startIcon.SetActive(false);
            }

            dailyIcon.gameObject.SetActive(onlyDaily);
        }
    }
}
