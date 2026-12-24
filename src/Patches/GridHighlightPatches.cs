using System.Reflection;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class GridHighlightPatches
{
    private const string BorderName = "NoFitBorder";

    public static void Enable()
    {
        new NoFitOutlinePatch().Enable();
        new HideNoFitOutlinePatch().Enable();
        new ResetNoFitOutlinePatch().Enable();
    }

    private static void HideBorder(GridView gridView)
    {
        Transform border = gridView.transform.Find(BorderName);
        if (border != null)
        {
            border.gameObject.SetActive(false);
        }
    }

    public class NoFitOutlinePatch : ModulePatch
    {
        private static GameObject Template;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.HighlightItemViewPosition));
        }

        [PatchPostfix]
        public static void PatchPostfix(GridView __instance, DragItemContext itemContext, bool preview)
        {
            if (!Settings.NoFitBorder.Value || preview)
            {
                return;
            }

            if (!__instance._highlightPanel.IsActive() || __instance._highlightPanel.color != GridView.InvalidOperationColor)
            {
                HideBorder(__instance);
                return;
            }

            GameObject border = __instance.transform.Find(BorderName)?.gameObject;
            if (border == null)
            {
                if (Template == null)
                {
                    Template = CreateTemplate();
                    if (Template == null)
                    {
                        return;
                    }
                }

                border = UnityEngine.Object.Instantiate(Template, __instance.transform);
                border.name = BorderName;
            }

            IntVec2 size = itemContext.Item.CalculateRotatedSize(itemContext.ItemRotation);
            LocationInGrid locationInGrid = __instance.CalculateItemLocation(itemContext);

            int minX = locationInGrid.x;
            int minY = locationInGrid.y;
            int maxX = minX + size.X;
            int maxY = minY + size.Y;

            if (minX >= 0 && minX <= __instance.Grid.GridWidth &&
                minY >= 0 && minY <= __instance.Grid.GridHeight &&
                maxX >= 0 && maxX <= __instance.Grid.GridWidth &&
                maxY >= 0 && maxY <= __instance.Grid.GridHeight)
            {
                border.SetActive(false);
                return;
            }

            var borderRect = border.RectTransform();
            borderRect.localScale = Vector3.one;
            borderRect.pivot = new Vector2(0f, 1f);
            borderRect.anchorMin = new Vector2(0f, 1f);
            borderRect.anchorMax = new Vector2(0f, 1f);
            borderRect.localPosition = Vector3.zero;

            borderRect.anchoredPosition = new Vector2(minX * 63, -minY * 63);
            borderRect.sizeDelta = new Vector2((maxX - minX) * 63, (maxY - minY) * 63);

            border.GetComponent<Image>().color = Color.red;
            border.SetActive(true);
        }

        private static GameObject CreateTemplate()
        {
            // Do this once to find a border to copy
            var someItemView = Singleton<CommonUI>.Instance.GetComponentInChildren<ItemView>();
            if (someItemView == null)
            {
                return null;
            }

            var border = someItemView.transform.Find("Border");
            if (border == null)
            {
                return null;
            }

            // The pixel perfect scaler isn't needed, and it logs an error when it wakes up on a border that is anchored like ours.
            // It never wakes up inside an inactive object.
            var holder = new GameObject("UIFixesTemplates");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);

            GameObject template = UnityEngine.Object.Instantiate(border.gameObject, holder.transform);
            var scaler = template.GetComponent<PixelPerfectSpriteScaler>();
            if (scaler != null)
            {
                UnityEngine.Object.DestroyImmediate(scaler);
            }

            return template;
        }
    }

    public class HideNoFitOutlinePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.DisableHighlight));
        }

        [PatchPostfix]
        public static void Postfix(GridView __instance)
        {
            HideBorder(__instance);
        }
    }

    // The grid may have been closed in the middle of a drag
    public class ResetNoFitOutlinePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.Show));
        }

        [PatchPostfix]
        public static void Postfix(GridView __instance)
        {
            HideBorder(__instance);
        }
    }
}
