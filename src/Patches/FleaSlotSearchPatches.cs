using System.Reflection;
using EFT;
using EFT.HandBook;
using EFT.UI.Ragfair;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class FleaSlotSearchPatches
{
    public static void Enable()
    {
        new HandbookWorkaroundPatch().Enable();
        new LinkedSlotSearchPatch().Enable();
        new MyOffersPatch().Enable();
    }

    // Ragfair search strings are round-tripped through the handbook, so keeping the added suffix requires these shenanigans
    public class HandbookWorkaroundPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagFair), nameof(RagFair.SetSearches));
        }

        [PatchPrefix]
        public static void Prefix(RagFair __instance, Il2CppReferenceArray<RagfairSearch> searches, ref string __state)
        {
            if (!Settings.EnableSlotSearch.Value)
            {
                return;
            }

            for (int i = 0; i < searches.Length; i++)
            {
                RagfairSearch search = searches[i];
                if (search.Type != EFilterType.LinkedSearch || !search.StringValue.Contains(':'))
                {
                    continue;
                }

                __state = search.StringValue.Split(':')[0];
                HandbookNode node = __instance._handbook[__state];
                if (node != null)
                {
                    // If the id is in the handbook (any mod slots on actual items), 
                    // fake out the id so the filter is generated with the slot suffix
                    node.Data.Id = search.StringValue;
                }
                else
                {
                    // If the id is not, like equipment slots, inject a dummy node
                    HandbookData dummyData = new()
                    {
                        Id = search.StringValue
                    };
                    HandbookNode dummyNode = new()
                    {
                        Data = dummyData,
                        IsDummy = true
                    };
                    __instance._handbook.StructuredItems.AddVirtual(__state, dummyNode);
                }

                searches[i] = new(EFilterType.LinkedSearch, __state, search.Add);
                break;
            }
        }

        [PatchPostfix]
        public static void Postfix(RagFair __instance, string __state)
        {
            if (!Settings.EnableSlotSearch.Value)
            {
                return;
            }

            if (__state != null)
            {
                HandbookNode node = __instance._handbook[__state];
                if (node.IsDummy)
                {
                    // We injected this dummy node, remove it
                    __instance._handbook.StructuredItems.RemoveVirtual(__state);
                }
                else
                {
                    // Restore the Id back to its normal value
                    node.Data.Id = __state;
                }
            }
        }
    }

    // The normal route doesn't accept an id with a slot suffix, so send these searches to the server mod's version of it
    public class LinkedSlotSearchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EftClientBackendSession), nameof(EftClientBackendSession.GetOffers));
        }

        [PatchPrefix]
        public static void Prefix(EftClientBackendSession __instance, string linkedSearchId, ref string __state)
        {
            if (string.IsNullOrEmpty(linkedSearchId) || !linkedSearchId.Contains(':'))
            {
                return;
            }

            // The method appends /client/ragfair/find to this
            __state = __instance._backendUrls.RagFair;
            __instance._backendUrls.RagFair = __state + "/uifixes";
        }

        [PatchFinalizer]
        public static void Finalizer(EftClientBackendSession __instance, string __state)
        {
            if (__state != null)
            {
                __instance._backendUrls.RagFair = __state;
            }
        }
    }

    // In normal flows, displaying my offers will clear filters
    // After adding an offer, this method gets called without doing that, which would be harmless except for my linked search id
    // But can't just force the filters to clear since you might be on the normal ragfair page
    // So just don't do this at all unless you're on the my offers page
    public class MyOffersPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagFair), nameof(RagFair.FilterMyOffers));
        }

        [PatchPrefix]
        public static bool Prefix(RagFair __instance)
        {
            return __instance.FilterRule.ViewListType == EViewListType.MyOffers;
        }
    }
}
