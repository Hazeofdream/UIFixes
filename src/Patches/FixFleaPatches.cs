using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.HandBook;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine.UI;

namespace UIFixes;

public static class FixFleaPatches
{
    private static Il2CppSystem.Threading.Tasks.Task SearchFilterTask;

    public static void Enable()
    {
        // This is anal AF
        new DropdownHeightPatch().Enable();

        new OfferViewTweaksPatch().Enable();

        new SearchFilterPatch().Enable();
        new SearchPatch().Enable();

        // The other two don't call the first one's Awake()
        new SearchKeyPatch(typeof(BrowseCategoriesPanel)).Enable();
        new SearchKeyPatch(typeof(RagfairCategoriesPanel)).Enable();
        new SearchKeyPatch(typeof(HandbookCategoriesPanel)).Enable();
    }

    public class OfferViewTweaksPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(OfferView), nameof(OfferView.Awake));
        }

        [PatchPostfix]
        public static void Postfix(OfferView __instance)
        {
            // Intercept clicks on the actions area
            var blocker = __instance.transform.Find("Actions").gameObject.GetOrAddComponent<Button>();
            blocker.transition = Selectable.Transition.None;

            // But enable clicks specifically on the minimize button
            var minimizeButton = __instance.transform.Find("Actions/MinimizeButton").gameObject.GetOrAddComponent<Button>();
            minimizeButton.onClick.AddListener(new Action(() => __instance.OnPointerClick(null)));

            // Stop expiration clock from dancing around
            var timeLeft = __instance._expirationTimePanel.transform.Find("TimeLeft").GetComponent<HorizontalLayoutGroup>();
            timeLeft.childControlWidth = false;

            __instance.OnDestroyed(() => __instance = null);
        }
    }

    public class SearchFilterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Filter));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            SearchFilterTask = __result;
        }
    }

    public class SearchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagfairCategoriesPanel), nameof(RagfairCategoriesPanel.FindById));
        }

        [PatchPrefix]
        public static bool Prefix(RagfairCategoriesPanel __instance, string arg)
        {
            if (!Settings.ClearFiltersOnSearch.Value)
            {
                return true;
            }

            if (arg.StartsWith('#') || __instance.Ragfair == null || __instance.ViewListType != EViewListType.AllOffers)
            {
                return true;
            }

            if (SearchFilterTask != null && !SearchFilterTask.IsCompleted)
            {
                DoSearchAfter(SearchFilterTask, __instance);
                return true;
            }

            if (__instance.FilteredNodes.Values.Sum(node => node.Count) > 0)
            {
                return true;
            }

            DoSearch(__instance);
            return false;
        }

        private static async void DoSearchAfter(Il2CppSystem.Threading.Tasks.Task filterTask, RagfairCategoriesPanel panel)
        {
            // WhenAny, because it doesn't throw if the task failed
            await Task.WhenAny(filterTask.AsManaged());
            DoSearch(panel);
        }

        private static void DoSearch(RagfairCategoriesPanel panel)
        {
            if (panel.FilteredNodes.Values.Sum(node => node.Count) > 0)
            {
                return;
            }

            panel.Ragfair.CancellableFilters.Clear();

            FilterRule filterRule = panel.Ragfair.GetPreferredRule(EViewListType.AllOffers);
            filterRule.HandbookId = string.Empty;

            panel.Ragfair.AddSearchesInRule(filterRule, true);
        }
    }

    public class SearchKeyPatch(Type type) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(type, "Awake");
        }

        [PatchPostfix]
        public static void Postfix(BrowseCategoriesPanel __instance)
        {
            __instance.SearchInputField.GetOrAddComponent<SearchKeyListener>();
        }
    }

    public class DropdownHeightPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(DropDownBox), nameof(DropDownBox.Show));
        }

        [PatchPostfix]
        public static void Postfix(DropDownBox __instance)
        {
            if (__instance._maxVisibleHeight == 120f)
            {
                __instance._maxVisibleHeight = 150f;
            }
        }
    }
}
