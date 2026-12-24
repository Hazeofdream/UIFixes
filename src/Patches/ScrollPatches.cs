using System;
using System.Reflection;
using EFT.Hideout;
using EFT.Quests;
using EFT.UI;
using EFT.UI.Utilities.LightScroller;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFixes;

public static class ScrollPatches
{
    // The game handles Home, End, PageUp and PageDown itself in the stash, trader, flea market and messenger screens
    public static void Enable()
    {
        new MouseScrollingSpeedPatch().Enable();
        new LightScrollerSpeedPatch().Enable();

        new EnhanceHideoutScrollingPatch().Enable();
        new EnhanceTaskListScrollingPatch().Enable();
        new OpenLastTaskPatch().Enable();
    }

    private static bool HandleInput(ScrollRect scrollRect)
    {
        if (scrollRect == null || Plugin.TextboxActive())
        {
            return false;
        }

        if (Settings.UseHomeEnd.Value)
        {
            if (Input.GetKeyDown(KeyCode.Home))
            {
                scrollRect.verticalNormalizedPosition = 1f;
                return true;
            }
            if (Input.GetKeyDown(KeyCode.End))
            {
                scrollRect.verticalNormalizedPosition = 0f;
                return true;
            }
        }

        if (Settings.RebindPageUpDown.Value)
        {
            if (Input.GetKeyDown(KeyCode.PageUp))
            {
                scrollRect.verticalNormalizedPosition = Math.Min(1f, scrollRect.verticalNormalizedPosition + GetPageSize(scrollRect));
                return true;
            }

            if (Input.GetKeyDown(KeyCode.PageDown))
            {
                scrollRect.verticalNormalizedPosition = Math.Max(0f, scrollRect.verticalNormalizedPosition - GetPageSize(scrollRect));
                return true;
            }
        }

        return false;
    }

    private static float GetPageSize(ScrollRect scrollRect)
    {
        return scrollRect.RectTransform().rect.height / scrollRect.content.rect.height;
    }

    private static int GetMouseScrollMulti()
    {
        return Settings.UseRaidMouseScrollMulti.Value && Plugin.InRaid() ? Settings.MouseScrollMultiInRaid.Value : Settings.MouseScrollMulti.Value;
    }

    public class KeyScrollListener(IntPtr pointer) : MonoBehaviour(pointer)
    {
        private ScrollRect _scrollRect;

        public Action OnKeyScroll;

        public void Awake()
        {
            _scrollRect = GetComponent<ScrollRect>();
        }

        public void Update()
        {
            if (HandleInput(_scrollRect))
            {
                OnKeyScroll?.Invoke();
            }
        }

        public void OnDestroy()
        {
            this.LetGo();
        }
    }

    public class EnhanceHideoutScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AreaScreenSubstrate), nameof(AreaScreenSubstrate.Awake));
        }

        [PatchPostfix]
        public static void Postfix(AreaScreenSubstrate __instance)
        {
            ScrollRect scrollRect = __instance.transform.Find("Content/CurrentLevel/CurrentContainer/Scrollview")?.GetComponent<ScrollRect>();
            if (scrollRect == null)
            {
                return;
            }

            scrollRect.GetOrAddComponent<KeyScrollListener>();
        }
    }

    public class MouseScrollingSpeedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ScrollRectNoDrag), nameof(ScrollRectNoDrag.OnScroll));
        }

        [PatchPrefix]
        public static void Prefix(PointerEventData data)
        {
            data.scrollDelta *= GetMouseScrollMulti();
        }
    }

    public class LightScrollerSpeedPatch : ModulePatch
    {
        // Not Scroll(), because PageUp and PageDown go through that too
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(LightScroller), nameof(LightScroller.OnScroll));
        }

        [PatchPrefix]
        public static void Prefix(PointerEventData eventData)
        {
            eventData.scrollDelta *= GetMouseScrollMulti();
        }
    }

    public class EnhanceTaskListScrollingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TasksPanel), nameof(TasksPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(TasksPanel __instance)
        {
            __instance._scrollRect.GetOrAddComponent<KeyScrollListener>();
        }
    }

    public class OpenLastTaskPatch : ModulePatch
    {
        private static string LastQuestId = null;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(NotesTask), nameof(NotesTask.Show));
        }

        [PatchPostfix]
        public static void Postfix(NotesTask __instance, Quest quest)
        {
            string questId = quest.Id;
            UnityAction<bool> onTaskSelected = new Action<bool>(open => LastQuestId = open ? questId : null);

            Toggle toggle = __instance.GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(onTaskSelected);
            __instance.UI.OnDispose(() => toggle.onValueChanged.RemoveListener(onTaskSelected));

            if (questId == LastQuestId)
            {
                toggle.isOn = true;
            }
        }
    }
}
