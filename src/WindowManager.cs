using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using EFT.UI;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace UIFixes;

public class WindowManager(IntPtr pointer) : MonoBehaviour(pointer)
{
    private static readonly Il2CppSystem.Type InfoWindowType = Il2CppType.Of<InfoWindow>();
    private static readonly Il2CppSystem.Type GridWindowType = Il2CppType.Of<GridWindow>();

    private class OpenWindow(UIInputNode window, string itemId, Il2CppSystem.Type windowType)
    {
        public UIInputNode Window { get; set; } = window;
        public string ItemId { get; set; } = itemId;
        public Il2CppSystem.Type WindowType { get; set; } = windowType;
        public Vector2 Position { get; set; }
    }

    private readonly HashSet<OpenWindow> _openWindows = [];

    private readonly Dictionary<string, Vector2> _inspectWindowPositions = [];
    private readonly Dictionary<string, Vector2> _gridWindowPositions = [];

    // Windows that close along with the screen still count as open
    public static bool ClosingAllWindows = false;

    public static WindowManager Instance
    {
        get
        {
            if (field == null)
            {
                field = ItemUiContext.Instance.gameObject.GetOrAddComponent<WindowManager>();
            }

            return field;
        }
    }

    public void OnOpen(ItemUiContext.WindowData windowData)
    {
        if (windowData.WindowType != InfoWindowType && windowData.WindowType != GridWindowType)
        {
            return;
        }

        var openWindow = _openWindows.FirstOrDefault(w => w.ItemId == windowData.Item.Id && w.WindowType == windowData.WindowType);
        if (openWindow == null)
        {
            openWindow = new OpenWindow(windowData.Window, windowData.Item.Id, windowData.WindowType);
            _openWindows.Add(openWindow);
            CloseWithWindow(openWindow, windowData.WindowContext);
        }
        else if (openWindow.Window != windowData.Window)
        {
            openWindow.Window = windowData.Window;
            CloseWithWindow(openWindow, windowData.WindowContext);
        }

        if ((openWindow.WindowType == InfoWindowType && _inspectWindowPositions.TryGetValue(openWindow.ItemId, out Vector2 position)) ||
            (openWindow.WindowType == GridWindowType && _gridWindowPositions.TryGetValue(openWindow.ItemId, out position)))
        {
            openWindow.Window.RectTransform.anchoredPosition = position;
        }
    }

    private void CloseWithWindow(OpenWindow openWindow, WindowContext windowContext)
    {
        var window = openWindow.Window;
        windowContext.add_OnClose(Il2CppHelper.Once(() =>
        {
            // The same item may have a new window by now
            if (ClosingAllWindows || openWindow.Window != window)
            {
                return;
            }

            SaveItemWindowPosition(openWindow);
            _openWindows.Remove(openWindow);
        }));
    }

    public void SaveWindows()
    {
        foreach (var openWindow in _openWindows.ToArray())
        {
            if (openWindow.Window == null)
            {
                _openWindows.Remove(openWindow);
                continue;
            }

            SaveItemWindowPosition(openWindow);
            openWindow.Position = openWindow.Window.RectTransform.anchoredPosition;
        }
    }

    private void SaveItemWindowPosition(OpenWindow openWindow)
    {
        if (openWindow.Window == null)
        {
            return;
        }

        var position = openWindow.Window.RectTransform.anchoredPosition;
        if (openWindow.WindowType == InfoWindowType)
        {
            if (Settings.PerItemInspectPositions.Value)
            {
                _inspectWindowPositions[openWindow.ItemId] = position;
            }
            else
            {
                _inspectWindowPositions.Remove(openWindow.ItemId);
            }
        }
        else if (openWindow.WindowType == GridWindowType)
        {
            if (Settings.PerItemContainerPositions.Value)
            {
                _gridWindowPositions[openWindow.ItemId] = position;
            }
            else
            {
                _gridWindowPositions.Remove(openWindow.ItemId);
            }
        }
    }

    public void RestoreWindows(ItemContext baseContext)
    {
        var allItems = ItemUiContext.Instance._inventory.GetPlayerItems().ToArray();
        foreach (var openWindow in _openWindows.ToArray()) // copy since I might modify original
        {
            openWindow.Window = null; // Clear this so no old references

            var item = allItems.FirstOrDefault(i => i.Id == openWindow.ItemId);
            if (item == null)
            {
                _openWindows.Remove(openWindow);
                _inspectWindowPositions.Remove(openWindow.ItemId);
                _gridWindowPositions.Remove(openWindow.ItemId);
                continue;
            }

            using var itemContext = baseContext.CreateChild(item);
            if (openWindow.WindowType == InfoWindowType && Settings.SaveOpenInspectWindows.Value)
            {
                ItemUiContext.Instance.Inspect(itemContext, null);
            }
            else if (openWindow.WindowType == GridWindowType && Settings.SaveOpenContainerWindows.Value && item is CompoundItem compoundItem)
            {
                ItemUiContext.Instance.OpenItem(compoundItem, itemContext);
            }
        }
    }

    public void Clear()
    {
        _openWindows.Clear();
    }
}
